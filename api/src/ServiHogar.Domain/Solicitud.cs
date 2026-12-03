namespace ServiHogar.Domain;

/// <summary>
/// Solicitud de servicio creada por un cliente. Cuando el cliente acepta una oferta,
/// la solicitud se convierte en el "servicio" que atiende el tecnico (las rutas /api/servicios/{id}
/// usan el mismo Id).
///
/// Las reglas del negocio viven aqui (ofertas, aceptar, estados, cancelar con motivo, retiro del
/// tecnico, conformidad, vencimiento y ventana de cierre) para que no dependan de la base de datos
/// y se puedan probar con pruebas unitarias.
/// </summary>
public class Solicitud
{
    public int Id { get; set; }
    public string Categoria { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public double? Latitud { get; set; }
    public double? Longitud { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaActualizacion { get; set; }

    /// <summary>Notas del tecnico sobre el trabajo realizado (se escriben al subir la evidencia).</summary>
    public string? NotasTecnico { get; set; }

    public string Estado { get; set; } = EstadosSolicitud.Pendiente;

    // ---- Cierre del servicio ----
    /// <summary>Momento en que el tecnico marco Finalizado (abre la ventana de 48 h).</summary>
    public DateTime? FechaFinalizacion { get; set; }

    /// <summary>Respuesta del cliente a "¿El trabajo quedo bien?": Conforme o Problema.</summary>
    public string? Conformidad { get; set; }
    public string? ProblemaReportado { get; set; }
    public DateTime? FechaConformidad { get; set; }

    /// <summary>Cancelada automaticamente por pasar 7 dias sin elegir tecnico (se puede republicar).</summary>
    public bool Vencida { get; set; }

    // ---- Recordatorios ya enviados (para no repetirlos) ----
    public DateTime? RecordatorioOfertas { get; set; }
    public DateTime? RecordatorioCalificar { get; set; }
    public DateTime? RecordatorioEnCamino { get; set; }

    public int ClienteId { get; set; }
    public Usuario Cliente { get; set; } = null!;

    public int? TecnicoId { get; set; }
    public Usuario? Tecnico { get; set; }

    public ICollection<Oferta> Ofertas { get; set; } = new List<Oferta>();
    public Resena? Resena { get; set; }
    public ICollection<Mensaje> Mensajes { get; set; } = new List<Mensaje>();
    public ICollection<Archivo> Archivos { get; set; } = new List<Archivo>();
    public ICollection<HistorialEstado> Historial { get; set; } = new List<HistorialEstado>();

    public bool EsDelCliente(int usuarioId) => ClienteId == usuarioId;
    public bool EsDelTecnico(int usuarioId) => TecnicoId == usuarioId;

    // ------------------------------------------------------------------ Ofertas

    /// <summary>Registra la oferta de un tecnico. Solo una oferta por tecnico y solo si esta Pendiente.</summary>
    public Oferta AgregarOferta(int tecnicoId, decimal precio, string tiempoEstimado, DateTime ahora)
    {
        if (Estado != EstadosSolicitud.Pendiente)
            throw new ReglaNegocioException("Solo se puede ofertar en solicitudes pendientes.");

        if (Ofertas.Any(o => o.TecnicoId == tecnicoId))
            throw new ReglaNegocioException("Ya enviaste una oferta para esta solicitud.");

        var oferta = new Oferta
        {
            SolicitudId = Id,
            TecnicoId = tecnicoId,
            Precio = precio,
            TiempoEstimado = tiempoEstimado,
            FechaCreacion = ahora
        };
        Ofertas.Add(oferta);
        return oferta;
    }

    /// <summary>Oferta propia que todavia se puede cambiar o retirar (solicitud Pendiente y no aceptada).</summary>
    private Oferta OfertaEditable(int ofertaId, int tecnicoId)
    {
        var oferta = Ofertas.FirstOrDefault(o => o.Id == ofertaId)
            ?? throw new ReglaNegocioException("La oferta no pertenece a esta solicitud.");
        if (oferta.TecnicoId != tecnicoId)
            throw new ReglaNegocioException("Solo puedes modificar tus propias ofertas.");
        if (Estado != EstadosSolicitud.Pendiente || oferta.Aceptada)
            throw new ReglaNegocioException("La oferta ya no se puede modificar: el cliente ya eligio tecnico.");
        return oferta;
    }

    /// <summary>El tecnico corrige el precio o el tiempo de su oferta mientras el cliente no elija.</summary>
    public Oferta EditarOferta(int ofertaId, int tecnicoId, decimal precio, string tiempoEstimado, DateTime ahora)
    {
        var oferta = OfertaEditable(ofertaId, tecnicoId);
        oferta.Precio = precio;
        oferta.TiempoEstimado = tiempoEstimado;
        oferta.FechaCreacion = ahora;
        return oferta;
    }

    /// <summary>El tecnico retira su oferta. Devuelve la oferta para borrarla de la base de datos.</summary>
    public Oferta RetirarOferta(int ofertaId, int tecnicoId)
    {
        var oferta = OfertaEditable(ofertaId, tecnicoId);
        Ofertas.Remove(oferta);
        return oferta;
    }

    /// <summary>El cliente elige una oferta: se asigna el tecnico y la solicitud pasa a Aceptada.</summary>
    public Oferta AceptarOferta(int ofertaId, DateTime ahora)
    {
        if (Estado != EstadosSolicitud.Pendiente)
            throw new ReglaNegocioException("La solicitud ya no esta pendiente.");

        var oferta = Ofertas.FirstOrDefault(o => o.Id == ofertaId)
            ?? throw new ReglaNegocioException("La oferta no pertenece a esta solicitud.");

        oferta.Aceptada = true;
        TecnicoId = oferta.TecnicoId;
        RecordatorioEnCamino = null;
        RegistrarEstado(EstadosSolicitud.Aceptada, ClienteId, ahora);
        return oferta;
    }

    // ------------------------------------------------------------------ Estados

    /// <summary>Cambia el estado respetando el orden permitido para cada rol (ver EstadosSolicitud).</summary>
    public void CambiarEstado(string nuevoEstado, string rol, int usuarioId, DateTime ahora)
    {
        if (!EstadosSolicitud.Existe(nuevoEstado))
            throw new ReglaNegocioException($"El estado '{nuevoEstado}' no existe.");

        if (!EstadosSolicitud.PuedeCambiar(Estado, nuevoEstado, rol))
            throw new ReglaNegocioException($"No se puede pasar de '{Estado}' a '{nuevoEstado}'.");

        if (nuevoEstado == EstadosSolicitud.Cancelada)
            throw new ReglaNegocioException("Para cancelar indica el motivo.");

        // El cliente necesita una prueba del trabajo: al menos una foto del "despues".
        if (nuevoEstado == EstadosSolicitud.Finalizada && !Archivos.Any(a => a.Tipo == TiposArchivo.Evidencia))
            throw new ReglaNegocioException("Sube al menos una foto del trabajo terminado antes de finalizar.");

        if (nuevoEstado == EstadosSolicitud.Finalizada) FechaFinalizacion = ahora;
        RegistrarEstado(nuevoEstado, usuarioId, ahora);
    }

    /// <summary>Cancela con motivo obligatorio (cliente: Pendiente, Aceptada o EnCamino; admin: cualquiera no final).</summary>
    public void Cancelar(string rol, int usuarioId, string? motivo, DateTime ahora)
    {
        var limpio = ServicioReglas.ValidarMotivo(motivo);
        if (!EstadosSolicitud.PuedeCambiar(Estado, EstadosSolicitud.Cancelada, rol))
            throw new ReglaNegocioException($"No se puede cancelar una solicitud en estado '{Estado}'.");
        RegistrarEstado(EstadosSolicitud.Cancelada, usuarioId, ahora, limpio);
    }

    /// <summary>
    /// El tecnico asignado no podra asistir (Aceptada o EnCamino): la solicitud vuelve a Pendiente,
    /// se borra su oferta y las demas ofertas siguen disponibles para que el cliente elija otra.
    /// </summary>
    public Oferta? RetirarTecnico(int tecnicoId, string? motivo, DateTime ahora)
    {
        var limpio = ServicioReglas.ValidarMotivo(motivo);
        if (!EsDelTecnico(tecnicoId))
            throw new ReglaNegocioException("Solo el tecnico asignado puede retirarse del servicio.");
        if (Estado is not (EstadosSolicitud.Aceptada or EstadosSolicitud.EnCamino))
            throw new ReglaNegocioException("Solo puedes retirarte antes de comenzar el trabajo.");

        var suya = Ofertas.FirstOrDefault(o => o.TecnicoId == tecnicoId);
        if (suya is not null) Ofertas.Remove(suya);
        TecnicoId = null;
        Tecnico = null;
        RecordatorioOfertas = null;
        RecordatorioEnCamino = null;
        RegistrarEstado(EstadosSolicitud.Pendiente, tecnicoId, ahora, "El tecnico se retiro: " + limpio);
        return suya;
    }

    // ------------------------------------------------------------------ Cierre

    /// <summary>Hasta cuando siguen abiertos el chat y las evidencias despues de finalizar.</summary>
    public DateTime? FechaCierre
    {
        get
        {
            if (Estado != EstadosSolicitud.Finalizada || FechaFinalizacion is null) return null;
            var cierre = FechaFinalizacion.Value.AddHours(ServicioReglas.HorasVentanaCierre);
            // Si el cliente reporto un problema, hay 48 h mas para resolverlo por chat.
            if (Conformidad == Conformidades.Problema && FechaConformidad is DateTime reporte)
                cierre = Max(cierre, reporte.AddHours(ServicioReglas.HorasVentanaCierre));
            return cierre;
        }
    }

    private bool VentanaAbierta(DateTime ahora) => FechaCierre is DateTime cierre && ahora <= cierre;

    public bool PermiteChat(DateTime ahora) =>
        Estado is EstadosSolicitud.Aceptada or EstadosSolicitud.EnCamino or EstadosSolicitud.EnProceso ||
        (Estado == EstadosSolicitud.Finalizada && VentanaAbierta(ahora));

    public bool PermiteEvidencias(DateTime ahora) =>
        Estado == EstadosSolicitud.EnProceso || (Estado == EstadosSolicitud.Finalizada && VentanaAbierta(ahora));

    /// <summary>El cliente responde "¿El trabajo quedo bien?". Una sola vez y solo con el servicio Finalizado.</summary>
    public void RegistrarConformidad(bool conforme, string? problema, DateTime ahora)
    {
        if (Estado != EstadosSolicitud.Finalizada)
            throw new ReglaNegocioException("Solo se puede confirmar un servicio finalizado.");
        if (Conformidad is not null)
            throw new ReglaNegocioException("Ya respondiste si el trabajo quedo bien.");

        if (conforme)
        {
            Conformidad = Conformidades.Conforme;
        }
        else
        {
            var texto = problema?.Trim() ?? string.Empty;
            if (texto.Length < ServicioReglas.ProblemaMinimo || texto.Length > ServicioReglas.ProblemaMaximo)
                throw new ReglaNegocioException(
                    $"Describe el problema (entre {ServicioReglas.ProblemaMinimo} y {ServicioReglas.ProblemaMaximo} caracteres).");
            Conformidad = Conformidades.Problema;
            ProblemaReportado = texto;
        }
        FechaConformidad = ahora;
    }

    /// <summary>El cliente califica al tecnico. Solo una vez y solo cuando el servicio esta Finalizado.</summary>
    public Resena Calificar(int calificacion, string? comentario, DateTime ahora)
    {
        if (Estado != EstadosSolicitud.Finalizada)
            throw new ReglaNegocioException("Solo se puede calificar un servicio finalizado.");

        if (Resena is not null)
            throw new ReglaNegocioException("Este servicio ya fue calificado.");

        if (calificacion is < 1 or > 5)
            throw new ReglaNegocioException("La calificacion debe estar entre 1 y 5.");

        Resena = new Resena
        {
            SolicitudId = Id,
            TecnicoId = TecnicoId ?? 0,
            Calificacion = calificacion,
            Comentario = comentario?.Trim() ?? string.Empty,
            FechaCreacion = ahora
        };
        return Resena;
    }

    // ------------------------------------------------------------------ Vencimiento

    /// <summary>Pendiente desde hace 7 dias o mas sin que el cliente eligiera tecnico.</summary>
    public bool DebeVencer(DateTime ahora) =>
        Estado == EstadosSolicitud.Pendiente && FechaCreacion.AddDays(ServicioReglas.DiasVencimiento) <= ahora;

    public void Vencer(DateTime ahora)
    {
        if (!DebeVencer(ahora)) throw new ReglaNegocioException("La solicitud aun no vence.");
        Vencida = true;
        RegistrarEstado(EstadosSolicitud.Cancelada, ClienteId, ahora,
            $"Vencio: pasaron {ServicioReglas.DiasVencimiento} dias sin elegir tecnico.");
    }

    /// <summary>
    /// El cliente vuelve a publicar una solicitud vencida: queda Pendiente como nueva.
    /// Las ofertas viejas se descartan (los precios pudieron cambiar). Devuelve las ofertas a borrar.
    /// </summary>
    public IReadOnlyList<Oferta> Republicar(DateTime ahora)
    {
        if (Estado != EstadosSolicitud.Cancelada || !Vencida)
            throw new ReglaNegocioException("Solo se pueden republicar solicitudes vencidas.");

        var viejas = Ofertas.ToList();
        foreach (var o in viejas) Ofertas.Remove(o);
        Vencida = false;
        FechaCreacion = ahora;
        RecordatorioOfertas = null;
        RegistrarEstado(EstadosSolicitud.Pendiente, ClienteId, ahora, "Republicada por el cliente.");
        return viejas;
    }

    /// <summary>Ultimo motivo registrado al cancelar (o vencer).</summary>
    public string? MotivoCancelacion =>
        Estado == EstadosSolicitud.Cancelada
            ? Historial.Where(h => h.Estado == EstadosSolicitud.Cancelada).OrderBy(h => h.Fecha).LastOrDefault()?.Motivo
            : null;

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

    private void RegistrarEstado(string nuevoEstado, int usuarioId, DateTime ahora, string? motivo = null)
    {
        Estado = nuevoEstado;
        FechaActualizacion = ahora;
        Historial.Add(new HistorialEstado
        {
            SolicitudId = Id,
            Estado = nuevoEstado,
            UsuarioId = usuarioId,
            Fecha = ahora,
            Motivo = motivo
        });
    }
}

/// <summary>Cada cambio de estado queda registrado para mostrar la linea de tiempo del servicio.</summary>
public class HistorialEstado
{
    public int Id { get; set; }
    public string Estado { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }

    /// <summary>Motivo de la cancelacion, del retiro del tecnico o del vencimiento.</summary>
    public string? Motivo { get; set; }

    public int SolicitudId { get; set; }
    public Solicitud Solicitud { get; set; } = null!;

    public int UsuarioId { get; set; }
}

public static class Conformidades
{
    public const string Conforme = "Conforme";
    public const string Problema = "Problema";
}

/// <summary>Tiempos y limites del ciclo del servicio.</summary>
public static class ServicioReglas
{
    public const int DiasVencimiento = 7;
    public const int HorasVentanaCierre = 48;
    public const int HorasRecordatorioOfertas = 24;
    public const int HorasRecordatorioCalificar = 24;
    public const int HorasRecordatorioEnCamino = 3;
    public const int MotivoMinimo = 5;
    public const int MotivoMaximo = 300;
    public const int ProblemaMinimo = 10;
    public const int ProblemaMaximo = 500;

    public static string ValidarMotivo(string? motivo)
    {
        var texto = motivo?.Trim() ?? string.Empty;
        if (texto.Length < MotivoMinimo || texto.Length > MotivoMaximo)
            throw new ReglaNegocioException($"Indica el motivo (entre {MotivoMinimo} y {MotivoMaximo} caracteres).");
        return texto;
    }

    /// <summary>Para detectar solicitudes duplicadas: minusculas y espacios simples.</summary>
    public static string Normalizar(string texto) =>
        string.Join(' ', texto.Trim().ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
