using ServiHogar.Domain;

namespace ServiHogar.Application;

/// <summary>
/// Casos de uso del ciclo de vida de una solicitud / servicio:
/// crear -> recibir ofertas -> aceptar -> en camino -> en proceso -> finalizada -> resena.
///
/// Este servicio decide QUIEN puede hacer cada cosa (dueno, tecnico asignado, admin) y
/// delega en la entidad Solicitud las reglas de estado. Despues de cada cambio importante
/// avisa a la otra persona con una notificacion push.
/// </summary>
public class SolicitudService
{
    private readonly ISolicitudRepository _solicitudes;
    private readonly IUsuarioRepository _usuarios;
    private readonly ICategoriaRepository _categorias;
    private readonly IUnidadDeTrabajo _unidad;
    private readonly ArchivoService _archivos;
    private readonly INotificador _notificador;
    private readonly TimeProvider _reloj;

    public const int EvidenciasMaximas = 10;
    public const double RadioMaximoKm = 100;

    public SolicitudService(
        ISolicitudRepository solicitudes,
        IUsuarioRepository usuarios,
        ICategoriaRepository categorias,
        IUnidadDeTrabajo unidad,
        ArchivoService archivos,
        INotificador notificador,
        TimeProvider reloj)
    {
        _solicitudes = solicitudes;
        _usuarios = usuarios;
        _categorias = categorias;
        _unidad = unidad;
        _archivos = archivos;
        _notificador = notificador;
        _reloj = reloj;
    }

    private DateTime Ahora => _reloj.GetUtcNow().UtcDateTime;

    // ------------------------------------------------------------------ Consultas

    /// <summary>
    /// Cliente: sus solicitudes. Tecnico: servicios asignados y solicitudes donde oferto.
    /// Admin: todas.
    /// </summary>
    public async Task<PaginaDto<SolicitudListadoDto>> ListarAsync(
        UsuarioActual usuario, int pagina, int tamano, CancellationToken ct = default)
    {
        (pagina, tamano) = PaginaDto<SolicitudListadoDto>.Normalizar(pagina, tamano);
        var (items, total) = await _solicitudes.ListarAsync(usuario, pagina, tamano, ct);

        return new PaginaDto<SolicitudListadoDto>
        {
            Items = items.Select(Mapeo.Listado<SolicitudListadoDto>).ToList(),
            Pagina = pagina,
            Tamano = tamano,
            Total = total
        };
    }

    /// <summary>Solicitudes pendientes dentro de <paramref name="radioKm"/>, ordenadas de la mas cercana a la mas lejana.</summary>
    public async Task<PaginaDto<SolicitudCercanaDto>> ListarCercanasAsync(
        UsuarioActual tecnico, double lat, double lng, double radioKm, int pagina, int tamano,
        CancellationToken ct = default)
    {
        if (!tecnico.EsTecnico)
            throw new AccesoDenegadoException("Solo los tecnicos pueden buscar solicitudes cercanas.");

        if (!Geo.CoordenadasValidas(lat, lng))
            throw new ValidacionException("Ubicacion", "Latitud debe estar entre -90 y 90 y longitud entre -180 y 180.");

        if (radioKm <= 0 || radioKm > RadioMaximoKm)
            throw new ValidacionException("RadioKm", $"El radio debe estar entre 1 y {RadioMaximoKm} km.");

        (pagina, tamano) = PaginaDto<SolicitudCercanaDto>.Normalizar(pagina, tamano);

        var pendientes = await _solicitudes.ListarPendientesConUbicacionAsync(ct);
        var cercanas = pendientes
            .Select(s => (Solicitud: s, Distancia: Geo.DistanciaKm(lat, lng, s.Latitud!.Value, s.Longitud!.Value)))
            .Where(x => x.Distancia <= radioKm)
            .OrderBy(x => x.Distancia)
            .ToList();

        var items = cercanas
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .Select(x =>
            {
                var dto = Mapeo.Listado<SolicitudCercanaDto>(x.Solicitud);
                dto.DistanciaKm = Math.Round(x.Distancia, 2);
                dto.YaOferte = x.Solicitud.Ofertas.Any(o => o.TecnicoId == tecnico.Id);
                return dto;
            })
            .ToList();

        return new PaginaDto<SolicitudCercanaDto> { Items = items, Pagina = pagina, Tamano = tamano, Total = cercanas.Count };
    }

    public async Task<SolicitudDetalleDto> ObtenerDetalleAsync(int id, UsuarioActual usuario, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);

        var esParticipante = solicitud.EsDelCliente(usuario.Id) || solicitud.EsDelTecnico(usuario.Id);
        var tecnicoPuedeVer = usuario.EsTecnico &&
            (solicitud.Estado == EstadosSolicitud.Pendiente || solicitud.Ofertas.Any(o => o.TecnicoId == usuario.Id));

        if (!usuario.EsAdmin && !esParticipante && !tecnicoPuedeVer)
            throw new AccesoDenegadoException("No tienes permiso para ver esta solicitud.");

        // Un tecnico que no es el asignado solo ve su propia oferta (no la de la competencia).
        var ofertasVisibles = usuario.EsTecnico && !solicitud.EsDelTecnico(usuario.Id)
            ? solicitud.Ofertas.Where(o => o.TecnicoId == usuario.Id).ToList()
            : solicitud.Ofertas.ToList();

        var calificaciones = await _usuarios.ObtenerCalificacionesAsync(ofertasVisibles.Select(o => o.TecnicoId), ct);

        var dto = Mapeo.Listado<SolicitudDetalleDto>(solicitud);
        dto.Latitud = solicitud.Latitud;
        dto.Longitud = solicitud.Longitud;
        dto.FechaActualizacion = solicitud.FechaActualizacion;
        dto.Fotos = solicitud.Archivos.Where(a => a.Tipo == TiposArchivo.FotoProblema).Select(Mapeo.Archivo).ToList();
        dto.Evidencias = solicitud.Archivos.Where(a => a.Tipo == TiposArchivo.Evidencia).Select(Mapeo.Archivo).ToList();
        dto.Ofertas = ofertasVisibles
            .OrderBy(o => o.Precio)
            .Select(o => Mapeo.Oferta(o, calificaciones))
            .ToList();
        dto.Historial = solicitud.Historial
            .OrderBy(h => h.Fecha)
            .Select(h => new HistorialEstadoDto { Estado = h.Estado, Fecha = h.Fecha, Motivo = h.Motivo })
            .ToList();
        dto.PuedeChatear = esParticipante && solicitud.PermiteChat(Ahora);
        dto.PuedeSubirEvidencias = solicitud.EsDelTecnico(usuario.Id) && solicitud.PermiteEvidencias(Ahora);
        dto.NotasTecnico = solicitud.NotasTecnico;
        dto.FechaFinalizacion = solicitud.FechaFinalizacion;
        dto.FechaCierre = solicitud.FechaCierre;
        dto.MotivoCancelacion = solicitud.MotivoCancelacion;
        // El problema reportado solo lo ven las partes y el administrador.
        if (esParticipante || usuario.EsAdmin) dto.ProblemaReportado = solicitud.ProblemaReportado;
        return dto;
    }

    // ------------------------------------------------------------------ Cliente

    public async Task<SolicitudDetalleDto> CrearAsync(
        CrearSolicitudDto dto, IReadOnlyList<ArchivoEntrada> fotos, UsuarioActual cliente,
        CancellationToken ct = default)
    {
        if (!cliente.EsCliente)
            throw new AccesoDenegadoException("Solo los clientes pueden crear solicitudes.");

        ValidacionException.LanzarSiHayErrores(
            SolicitudReglas.ValidarSolicitud(dto.Categoria, dto.Descripcion, dto.Latitud, dto.Longitud, fotos.Count));

        var categoria = dto.Categoria.Trim();
        if (!await _categorias.ExisteActivaAsync(categoria, ct))
            throw new ValidacionException("Categoria", "La categoria no existe o no esta disponible.");

        ArchivoService.ValidarImagenes("Fotos", fotos);

        // Evita publicar dos veces lo mismo (doble toque o sin darse cuenta).
        var descripcionNormal = ServicioReglas.Normalizar(dto.Descripcion);
        var pendientes = await _solicitudes.ListarPendientesDelClienteAsync(cliente.Id, ct);
        if (pendientes.Any(p => p.Categoria.Equals(categoria, StringComparison.OrdinalIgnoreCase) &&
                                ServicioReglas.Normalizar(p.Descripcion) == descripcionNormal))
            throw new ReglaNegocioException("Ya tienes una solicitud pendiente igual. Revisa tus solicitudes activas.");

        var solicitud = new Solicitud
        {
            Categoria = categoria,
            Descripcion = dto.Descripcion.Trim(),
            Latitud = dto.Latitud,
            Longitud = dto.Longitud,
            FechaCreacion = Ahora,
            ClienteId = cliente.Id,
            Estado = EstadosSolicitud.Pendiente
        };
        solicitud.Historial.Add(new HistorialEstado { Estado = EstadosSolicitud.Pendiente, Fecha = Ahora, UsuarioId = cliente.Id });

        foreach (var foto in fotos)
        {
            var archivo = await _archivos.GuardarImagenAsync(foto, TiposArchivo.FotoProblema, cliente.Id, "solicitudes", ct);
            solicitud.Archivos.Add(archivo);
        }

        _solicitudes.Agregar(solicitud);
        await _unidad.GuardarCambiosAsync(ct);

        return await ObtenerDetalleAsync(solicitud.Id, cliente, ct);
    }

    public async Task AceptarOfertaAsync(int ofertaId, UsuarioActual cliente, CancellationToken ct = default)
    {
        var solicitud = await _solicitudes.ObtenerPorOfertaAsync(ofertaId, ct)
            ?? throw new NoEncontradoException("Oferta no encontrada.");

        if (!cliente.EsCliente || !solicitud.EsDelCliente(cliente.Id))
            throw new AccesoDenegadoException("Solo el cliente dueno de la solicitud puede aceptar ofertas.");

        var aceptada = solicitud.AceptarOferta(ofertaId, Ahora);
        await _unidad.GuardarCambiosAsync(ct);

        await _notificador.NotificarAsync(aceptada.TecnicoId, "Oferta aceptada",
            $"Tu oferta para \"{solicitud.Categoria}\" fue aceptada. Ya puedes ponerte en camino.",
            Datos(solicitud.Id), ct);

        foreach (var perdedora in solicitud.Ofertas.Where(o => o.Id != ofertaId))
        {
            await _notificador.NotificarAsync(perdedora.TecnicoId, "Oferta no seleccionada",
                $"El cliente eligio otra oferta para \"{solicitud.Categoria}\".", Datos(solicitud.Id), ct);
        }
    }

    public async Task CancelarAsync(int id, string? motivo, UsuarioActual usuario, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);

        if (!usuario.EsAdmin && !(usuario.EsCliente && solicitud.EsDelCliente(usuario.Id)))
            throw new AccesoDenegadoException("Solo el cliente dueno o un administrador pueden cancelar.");

        ValidarMotivo(motivo);
        solicitud.Cancelar(usuario.Rol, usuario.Id, motivo, Ahora);
        await _unidad.GuardarCambiosAsync(ct);
        var texto = motivo!.Trim();

        if (solicitud.TecnicoId is int tecnicoId)
        {
            await _notificador.NotificarAsync(tecnicoId, "Servicio cancelado",
                $"El servicio de \"{solicitud.Categoria}\" fue cancelado. Motivo: {texto}", Datos(solicitud.Id), ct);
        }
        else
        {
            // Pendiente: avisar a los tecnicos que ya habian ofertado.
            foreach (var oferta in solicitud.Ofertas)
                await _notificador.NotificarAsync(oferta.TecnicoId, "Solicitud cancelada",
                    $"El cliente cancelo la solicitud de \"{solicitud.Categoria}\".", Datos(solicitud.Id), ct);
        }
        if (usuario.EsAdmin)
        {
            await _notificador.NotificarAsync(solicitud.ClienteId, "Solicitud cancelada",
                $"Un administrador cancelo tu solicitud de \"{solicitud.Categoria}\".", Datos(solicitud.Id), ct);
        }
    }

    /// <summary>El cliente vuelve a publicar una solicitud que vencio (7 dias sin elegir tecnico).</summary>
    public async Task<SolicitudDetalleDto> RepublicarAsync(int id, UsuarioActual cliente, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);
        if (!cliente.EsCliente || !solicitud.EsDelCliente(cliente.Id))
            throw new AccesoDenegadoException("Solo el cliente dueno puede republicar la solicitud.");

        foreach (var vieja in solicitud.Republicar(Ahora)) _solicitudes.EliminarOferta(vieja);
        await _unidad.GuardarCambiosAsync(ct);
        return await ObtenerDetalleAsync(id, cliente, ct);
    }

    /// <summary>"¿El trabajo quedo bien?". Si hay un problema se avisa al tecnico y a los administradores.</summary>
    public async Task RegistrarConformidadAsync(int id, ConformidadDto dto, UsuarioActual cliente, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);
        if (!cliente.EsCliente || !solicitud.EsDelCliente(cliente.Id))
            throw new AccesoDenegadoException("Solo el cliente dueno del servicio puede confirmarlo.");

        if (!dto.Conforme)
        {
            var largo = dto.Problema?.Trim().Length ?? 0;
            if (largo < ServicioReglas.ProblemaMinimo || largo > ServicioReglas.ProblemaMaximo)
                throw new ValidacionException("Problema",
                    $"Describe el problema (entre {ServicioReglas.ProblemaMinimo} y {ServicioReglas.ProblemaMaximo} caracteres).");
        }

        solicitud.RegistrarConformidad(dto.Conforme, dto.Problema, Ahora);
        await _unidad.GuardarCambiosAsync(ct);

        if (dto.Conforme || solicitud.TecnicoId is not int tecnicoId) return;
        await _notificador.NotificarAsync(tecnicoId, "El cliente reporto un problema",
            $"Revisa el chat del servicio de \"{solicitud.Categoria}\": {solicitud.ProblemaReportado}", Datos(solicitud.Id), ct);
        foreach (var admin in await _usuarios.ListarIdsAdminsAsync(ct))
            await _notificador.NotificarAsync(admin, "Problema reportado",
                $"Servicio #{solicitud.Id} ({solicitud.Categoria}): {solicitud.ProblemaReportado}", Datos(solicitud.Id), ct);
    }

    public async Task CalificarAsync(int id, CrearResenaDto dto, UsuarioActual cliente, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);

        if (!cliente.EsCliente || !solicitud.EsDelCliente(cliente.Id))
            throw new AccesoDenegadoException("Solo el cliente dueno del servicio puede calificarlo.");

        if (dto.Comentario is not null && dto.Comentario.EnumerateRunes().Count() > SolicitudReglas.ComentarioMaximo)
            throw new ValidacionException("Comentario", $"El comentario puede tener como maximo {SolicitudReglas.ComentarioMaximo} caracteres.");

        solicitud.Calificar(dto.Calificacion, dto.Comentario, Ahora);
        await _unidad.GuardarCambiosAsync(ct);

        await _notificador.NotificarAsync(solicitud.TecnicoId!.Value, "Nueva resena",
            $"Recibiste {dto.Calificacion} estrella(s) por el servicio de \"{solicitud.Categoria}\".", Datos(solicitud.Id), ct);
    }

    // ------------------------------------------------------------------ Tecnico

    public async Task<OfertaDto> CrearOfertaAsync(int solicitudId, CrearOfertaDto dto, UsuarioActual tecnico, CancellationToken ct = default)
    {
        if (!tecnico.EsTecnico)
            throw new AccesoDenegadoException("Solo los tecnicos pueden enviar ofertas.");

        // Se consulta la BD (y no el token) porque el admin pudo aprobar o rechazar despues del login.
        var usuario = await _usuarios.ObtenerPorIdAsync(tecnico.Id, ct)
            ?? throw new NoAutorizadoException("Usuario no encontrado.");

        if (!usuario.EsTecnicoAprobado)
            throw new AccesoDenegadoException(
                "Tu cuenta de tecnico aun no ha sido verificada por un administrador.",
                CodigosError.TecnicoNoVerificado);

        ValidacionException.LanzarSiHayErrores(SolicitudReglas.ValidarOferta(dto.Precio, dto.TiempoEstimado));

        var solicitud = await ObtenerOFallarAsync(solicitudId, ct);
        var oferta = solicitud.AgregarOferta(tecnico.Id, dto.Precio, dto.TiempoEstimado.Trim(), Ahora);
        oferta.Tecnico = usuario;
        await _unidad.GuardarCambiosAsync(ct);

        await _notificador.NotificarAsync(solicitud.ClienteId, "Nueva oferta",
            $"{usuario.Nombre} ofrecio L {dto.Precio:0.00} para \"{solicitud.Categoria}\".", Datos(solicitud.Id), ct);

        var calificaciones = await _usuarios.ObtenerCalificacionesAsync(new[] { tecnico.Id }, ct);
        return Mapeo.Oferta(oferta, calificaciones);
    }

    /// <summary>El tecnico asignado no podra asistir: la solicitud vuelve a Pendiente para que el cliente elija otro.</summary>
    public async Task RetirarseAsync(int id, string? motivo, UsuarioActual tecnico, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);
        if (!tecnico.EsTecnico || !solicitud.EsDelTecnico(tecnico.Id))
            throw new AccesoDenegadoException("Solo el tecnico asignado puede retirarse del servicio.");

        ValidarMotivo(motivo);
        var suya = solicitud.RetirarTecnico(tecnico.Id, motivo, Ahora);
        if (suya is not null) _solicitudes.EliminarOferta(suya);
        await _unidad.GuardarCambiosAsync(ct);

        await _notificador.NotificarAsync(solicitud.ClienteId, "El tecnico no podra asistir",
            $"Motivo: {motivo!.Trim()}. Tu solicitud de \"{solicitud.Categoria}\" volvio a estar disponible" +
            (solicitud.Ofertas.Count > 0 ? $" y tienes {solicitud.Ofertas.Count} oferta(s) para elegir otro tecnico." : "."),
            Datos(solicitud.Id), ct);
        foreach (var oferta in solicitud.Ofertas)
            await _notificador.NotificarAsync(oferta.TecnicoId, "Solicitud disponible otra vez",
                $"La solicitud de \"{solicitud.Categoria}\" vuelve a estar abierta y tu oferta sigue activa.", Datos(solicitud.Id), ct);
    }

    /// <summary>El tecnico corrige su oferta mientras el cliente no haya elegido.</summary>
    public async Task<OfertaDto> EditarOfertaAsync(int ofertaId, CrearOfertaDto dto, UsuarioActual tecnico, CancellationToken ct = default)
    {
        if (!tecnico.EsTecnico) throw new AccesoDenegadoException("Solo los tecnicos pueden editar ofertas.");
        ValidacionException.LanzarSiHayErrores(SolicitudReglas.ValidarOferta(dto.Precio, dto.TiempoEstimado));

        var solicitud = await _solicitudes.ObtenerPorOfertaAsync(ofertaId, ct)
            ?? throw new NoEncontradoException("Oferta no encontrada.");
        var oferta = solicitud.EditarOferta(ofertaId, tecnico.Id, dto.Precio, dto.TiempoEstimado.Trim(), Ahora);
        await _unidad.GuardarCambiosAsync(ct);

        await _notificador.NotificarAsync(solicitud.ClienteId, "Oferta actualizada",
            $"{oferta.Tecnico?.Nombre ?? "Un tecnico"} cambio su oferta a L {dto.Precio:0.00} para \"{solicitud.Categoria}\".",
            Datos(solicitud.Id), ct);
        var calificaciones = await _usuarios.ObtenerCalificacionesAsync(new[] { tecnico.Id }, ct);
        return Mapeo.Oferta(oferta, calificaciones);
    }

    /// <summary>El tecnico retira su oferta mientras el cliente no haya elegido.</summary>
    public async Task RetirarOfertaAsync(int ofertaId, UsuarioActual tecnico, CancellationToken ct = default)
    {
        if (!tecnico.EsTecnico) throw new AccesoDenegadoException("Solo los tecnicos pueden retirar ofertas.");
        var solicitud = await _solicitudes.ObtenerPorOfertaAsync(ofertaId, ct)
            ?? throw new NoEncontradoException("Oferta no encontrada.");
        _solicitudes.EliminarOferta(solicitud.RetirarOferta(ofertaId, tecnico.Id));
        await _unidad.GuardarCambiosAsync(ct);
    }

    public async Task CambiarEstadoServicioAsync(int id, string nuevoEstado, UsuarioActual tecnico, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);

        if (!tecnico.EsTecnico || !solicitud.EsDelTecnico(tecnico.Id))
            throw new AccesoDenegadoException("Solo el tecnico asignado puede actualizar el estado del servicio.");

        solicitud.CambiarEstado(nuevoEstado, tecnico.Rol, tecnico.Id, Ahora);
        await _unidad.GuardarCambiosAsync(ct);

        var texto = nuevoEstado switch
        {
            EstadosSolicitud.EnCamino => "El tecnico va en camino a tu domicilio.",
            EstadosSolicitud.EnProceso => "El tecnico comenzo a trabajar.",
            EstadosSolicitud.Finalizada => "El servicio fue finalizado. ¿Quedo bien el trabajo? Confirmalo y califica al tecnico.",
            _ => $"El servicio cambio a {nuevoEstado}."
        };
        await _notificador.NotificarAsync(solicitud.ClienteId, "Actualizacion de tu servicio", texto, Datos(solicitud.Id), ct);
    }

    public async Task<List<ArchivoDto>> SubirEvidenciasAsync(
        int id, IReadOnlyList<ArchivoEntrada> fotos, UsuarioActual tecnico, CancellationToken ct = default) =>
        await SubirEvidenciasAsync(id, fotos, null, tecnico, ct);

    /// <summary>Sube fotos de evidencia y, opcionalmente, las notas del tecnico sobre el trabajo.</summary>
    public async Task<List<ArchivoDto>> SubirEvidenciasAsync(
        int id, IReadOnlyList<ArchivoEntrada> fotos, string? notas, UsuarioActual tecnico, CancellationToken ct = default)
    {
        notas = PerfilReglas.Limpiar(notas);
        if (notas is not null && notas.Length > 500)
            throw new ValidacionException("Notas", "Las notas pueden tener maximo 500 caracteres.");

        var solicitud = await ObtenerOFallarAsync(id, ct);

        if (!tecnico.EsTecnico || !solicitud.EsDelTecnico(tecnico.Id))
            throw new AccesoDenegadoException("Solo el tecnico asignado puede subir evidencias.");

        if (!solicitud.PermiteEvidencias(Ahora))
            throw new ReglaNegocioException(
                $"Las evidencias se suben con el servicio En proceso o hasta {ServicioReglas.HorasVentanaCierre} h despues de finalizar.");

        if (fotos.Count == 0)
            throw new ValidacionException("Fotos", "Debes enviar al menos una foto.");

        var actuales = solicitud.Archivos.Count(a => a.Tipo == TiposArchivo.Evidencia);
        if (actuales + fotos.Count > EvidenciasMaximas)
            throw new ValidacionException("Fotos", $"Se permiten como maximo {EvidenciasMaximas} evidencias por servicio.");

        ArchivoService.ValidarImagenes("Fotos", fotos);

        var nuevas = new List<Archivo>();
        foreach (var foto in fotos)
        {
            var archivo = await _archivos.GuardarImagenAsync(foto, TiposArchivo.Evidencia, tecnico.Id, "evidencias", ct);
            solicitud.Archivos.Add(archivo);
            nuevas.Add(archivo);
        }
        if (notas is not null) solicitud.NotasTecnico = notas;
        await _unidad.GuardarCambiosAsync(ct);

        await _notificador.NotificarAsync(solicitud.ClienteId, "Nuevas evidencias",
            "El tecnico subio fotos del trabajo realizado.", Datos(solicitud.Id), ct);

        return nuevas.Select(Mapeo.Archivo).ToList();
    }

    // ------------------------------------------------------------------ Chat

    public async Task<IReadOnlyList<MensajeDto>> ListarMensajesAsync(int id, UsuarioActual usuario, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);

        if (!usuario.EsAdmin && !solicitud.EsDelCliente(usuario.Id) && !solicitud.EsDelTecnico(usuario.Id))
            throw new AccesoDenegadoException("Solo el cliente y el tecnico asignado pueden ver este chat.");

        var mensajes = await _solicitudes.ListarMensajesAsync(id, ct);
        return mensajes.Select(Mapeo.Mensaje).ToList();
    }

    public async Task<MensajeDto> EnviarMensajeAsync(int id, CrearMensajeDto dto, UsuarioActual usuario, CancellationToken ct = default)
    {
        var solicitud = await ObtenerOFallarAsync(id, ct);

        var esCliente = solicitud.EsDelCliente(usuario.Id);
        if (!esCliente && !solicitud.EsDelTecnico(usuario.Id))
            throw new AccesoDenegadoException("Solo el cliente y el tecnico asignado pueden escribir en este chat.");

        if (!solicitud.PermiteChat(Ahora))
            throw new ReglaNegocioException(solicitud.Estado == EstadosSolicitud.Finalizada
                ? $"El chat se cerro {ServicioReglas.HorasVentanaCierre} h despues de finalizar el servicio."
                : "El chat esta disponible solo mientras hay un tecnico asignado.");

        var errores = new Dictionary<string, string[]>();
        SolicitudReglas.ValidarTexto(dto.Texto, "Texto", "El mensaje", SolicitudReglas.MensajeMaximo, errores);
        ValidacionException.LanzarSiHayErrores(errores);

        var emisor = esCliente ? solicitud.Cliente : solicitud.Tecnico!;
        var mensaje = new Mensaje
        {
            SolicitudId = id,
            EmisorId = usuario.Id,
            Emisor = emisor,
            Texto = dto.Texto.Trim(),
            FechaEnvio = Ahora
        };
        _solicitudes.AgregarMensaje(mensaje);
        await _unidad.GuardarCambiosAsync(ct);

        var destinatario = esCliente ? solicitud.TecnicoId!.Value : solicitud.ClienteId;
        await _notificador.NotificarAsync(destinatario, $"Mensaje de {emisor.Nombre}",
            mensaje.Texto.Length > 80 ? mensaje.Texto[..80] + "..." : mensaje.Texto,
            new Dictionary<string, string> { ["solicitudId"] = id.ToString(), ["tipo"] = "chat" }, ct);

        return Mapeo.Mensaje(mensaje);
    }

    // ------------------------------------------------------------------ Ayudantes

    private async Task<Solicitud> ObtenerOFallarAsync(int id, CancellationToken ct) =>
        await _solicitudes.ObtenerDetalleAsync(id, ct)
        ?? throw new NoEncontradoException("Solicitud no encontrada.");

    private static void ValidarMotivo(string? motivo)
    {
        var largo = motivo?.Trim().Length ?? 0;
        if (largo < ServicioReglas.MotivoMinimo || largo > ServicioReglas.MotivoMaximo)
            throw new ValidacionException("Motivo",
                $"Indica el motivo (entre {ServicioReglas.MotivoMinimo} y {ServicioReglas.MotivoMaximo} caracteres).");
    }

    private static Dictionary<string, string> Datos(int solicitudId) =>
        new() { ["solicitudId"] = solicitudId.ToString() };
}
