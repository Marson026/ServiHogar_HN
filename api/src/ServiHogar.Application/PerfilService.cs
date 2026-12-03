using ServiHogar.Domain;

namespace ServiHogar.Application;

/// <summary>
/// Perfil de usuario: editar datos basicos, foto o avatar, cambiar contrasena,
/// perfil publico del tecnico (con sus resenas) y su resumen de trabajos.
///
/// Privacidad:
///  - El correo y el rol no se cambian desde aqui.
///  - El telefono y la direccion solo los ve el propio usuario (no salen en el perfil publico).
///  - La foto de perfil la puede ver cualquier usuario con sesion (aparece en ofertas y chat).
/// </summary>
public class PerfilService
{
    public const int ResenasEnPerfil = 20;

    private readonly IUsuarioRepository _usuarios;
    private readonly ISolicitudRepository _solicitudes;
    private readonly IArchivoRepository _archivos;
    private readonly ArchivoService _archivoService;
    private readonly IAlmacenamientoArchivos _almacenamiento;
    private readonly IPasswordHasher _hasher;
    private readonly IUnidadDeTrabajo _unidad;

    public PerfilService(
        IUsuarioRepository usuarios,
        ISolicitudRepository solicitudes,
        IArchivoRepository archivos,
        ArchivoService archivoService,
        IAlmacenamientoArchivos almacenamiento,
        IPasswordHasher hasher,
        IUnidadDeTrabajo unidad)
    {
        _usuarios = usuarios;
        _solicitudes = solicitudes;
        _archivos = archivos;
        _archivoService = archivoService;
        _almacenamiento = almacenamiento;
        _hasher = hasher;
        _unidad = unidad;
    }

    // ------------------------------------------------------------------ Datos basicos

    public async Task<UsuarioDto> ActualizarAsync(int usuarioId, ActualizarPerfilDto dto, CancellationToken ct = default)
    {
        var usuario = await ObtenerUsuarioAsync(usuarioId, ct);

        var nombre = dto.Nombre?.Trim() ?? string.Empty;
        var telefono = PerfilReglas.Limpiar(dto.Telefono);
        var direccion = PerfilReglas.Limpiar(dto.Direccion);
        var especialidad = PerfilReglas.Limpiar(dto.Especialidad);
        var sobreMi = PerfilReglas.Limpiar(dto.SobreMi);
        var avatar = PerfilReglas.Limpiar(dto.Avatar);

        var errores = new Dictionary<string, string[]>();
        if (nombre.Length < 2 || nombre.Length > PerfilReglas.NombreMaximo)
            errores["Nombre"] = new[] { $"El nombre debe tener entre 2 y {PerfilReglas.NombreMaximo} caracteres." };
        if (!PerfilReglas.TelefonoValido(telefono))
            errores["Telefono"] = new[] { "Escribe un telefono valido (al menos 8 digitos)." };
        if (direccion is not null && direccion.Length > PerfilReglas.DireccionMaxima)
            errores["Direccion"] = new[] { $"La direccion puede tener maximo {PerfilReglas.DireccionMaxima} caracteres." };
        if (especialidad is not null && especialidad.Length > PerfilReglas.EspecialidadMaxima)
            errores["Especialidad"] = new[] { $"La especialidad puede tener maximo {PerfilReglas.EspecialidadMaxima} caracteres." };
        if (sobreMi is not null && sobreMi.Length > PerfilReglas.SobreMiMaximo)
            errores["SobreMi"] = new[] { $"\"Sobre mi\" puede tener maximo {PerfilReglas.SobreMiMaximo} caracteres." };
        if (!PerfilReglas.AvatarValido(avatar))
            errores["Avatar"] = new[] { "El avatar elegido no existe." };
        ValidacionException.LanzarSiHayErrores(errores);

        usuario.Nombre = nombre;
        usuario.Telefono = telefono;
        usuario.Direccion = direccion;
        usuario.Avatar = avatar;

        // Los datos profesionales solo aplican a tecnicos; para clientes se ignoran.
        if (usuario.Rol == Roles.Tecnico)
        {
            usuario.Especialidad = especialidad;
            usuario.SobreMi = sobreMi;
            if (dto.Disponible is bool disponible) usuario.Disponible = disponible;
        }

        await _unidad.GuardarCambiosAsync(ct);
        return Mapeo.Usuario(usuario);
    }

    // ------------------------------------------------------------------ Foto

    public async Task<UsuarioDto> SubirFotoAsync(int usuarioId, ArchivoEntrada? foto, CancellationToken ct = default)
    {
        if (foto is null)
            throw new ValidacionException("Foto", "Debes enviar una foto.");
        ArchivoService.ValidarImagenes("Foto", new[] { foto });

        var usuario = await ObtenerUsuarioAsync(usuarioId, ct);
        await BorrarFotoActualAsync(usuario, ct);

        var archivo = await _archivoService.GuardarImagenAsync(foto, TiposArchivo.FotoPerfil, usuario.Id, "perfiles", ct);
        _archivos.Agregar(archivo);
        await _unidad.GuardarCambiosAsync(ct); // primero se guarda el archivo para tener su Id

        usuario.FotoPerfilId = archivo.Id;
        await _unidad.GuardarCambiosAsync(ct);
        return Mapeo.Usuario(usuario);
    }

    public async Task<UsuarioDto> EliminarFotoAsync(int usuarioId, CancellationToken ct = default)
    {
        var usuario = await ObtenerUsuarioAsync(usuarioId, ct);
        await BorrarFotoActualAsync(usuario, ct);
        await _unidad.GuardarCambiosAsync(ct);
        return Mapeo.Usuario(usuario);
    }

    private async Task BorrarFotoActualAsync(Usuario usuario, CancellationToken ct)
    {
        if (usuario.FotoPerfilId is not int fotoId) return;
        var anterior = await _archivos.ObtenerPorIdAsync(fotoId, ct);
        if (anterior is not null)
        {
            await _almacenamiento.EliminarAsync(anterior.RutaRelativa, ct);
            _archivos.Eliminar(anterior);
        }
        usuario.FotoPerfilId = null;
    }

    // ------------------------------------------------------------------ Contrasena

    /// <summary>
    /// Cambia la contrasena. Si la cuenta ya tiene una, hay que escribir la actual.
    /// Las cuentas creadas solo con Google pueden crear su primera contrasena aqui.
    /// </summary>
    public async Task CambiarPasswordAsync(int usuarioId, CambiarPasswordDto dto, CancellationToken ct = default)
    {
        var usuario = await ObtenerUsuarioAsync(usuarioId, ct);

        if (usuario.TienePassword)
        {
            if (string.IsNullOrEmpty(dto.PasswordActual) || !_hasher.Verificar(dto.PasswordActual, usuario.PasswordHash))
                throw new ValidacionException("PasswordActual", "La contrasena actual no es correcta.");
            if (dto.PasswordActual == dto.PasswordNueva)
                throw new ValidacionException("PasswordNueva", "La nueva contrasena debe ser diferente de la actual.");
        }

        var error = AuthService.ValidarFortalezaPassword(dto.PasswordNueva);
        if (error is not null)
            throw new ValidacionException("PasswordNueva", error);

        usuario.PasswordHash = _hasher.Hash(dto.PasswordNueva);
        await _unidad.GuardarCambiosAsync(ct);
    }

    // ------------------------------------------------------------------ Tecnico

    /// <summary>Perfil publico: foto, oficios, experiencia, calificacion y ultimas resenas. Sin correo ni telefono.</summary>
    public async Task<PerfilTecnicoDto> ObtenerPerfilTecnicoAsync(int tecnicoId, CancellationToken ct = default)
    {
        var tecnico = await _usuarios.ObtenerPorIdAsync(tecnicoId, ct);
        if (tecnico is null || tecnico.Rol != Roles.Tecnico || tecnico.Eliminado)
            throw new NoEncontradoException("Tecnico no encontrado.");

        var calificaciones = await _usuarios.ObtenerCalificacionesAsync(new[] { tecnico.Id }, ct);
        calificaciones.TryGetValue(tecnico.Id, out var c);

        return new PerfilTecnicoDto
        {
            Id = tecnico.Id,
            Nombre = tecnico.Nombre,
            FotoPerfilId = tecnico.FotoPerfilId,
            Avatar = tecnico.Avatar,
            Especialidad = tecnico.Especialidad,
            SobreMi = tecnico.SobreMi,
            Verificado = tecnico.EsTecnicoAprobado,
            Calificacion = c is null ? null : Math.Round(c.Promedio, 1),
            TotalResenas = c?.Total ?? 0,
            TrabajosFinalizados = await _solicitudes.ContarFinalizadasDelTecnicoAsync(tecnico.Id, ct),
            MiembroDesde = tecnico.FechaRegistro,
            Resenas = (await _solicitudes.ListarResenasDeTecnicoAsync(tecnico.Id, ResenasEnPerfil, ct))
                .Select(r => new ResenaPublicaDto
                {
                    Calificacion = r.Calificacion,
                    Comentario = r.Comentario,
                    Fecha = r.Fecha,
                    NombreCliente = AbreviarNombre(r.NombreCliente)
                }).ToList()
        };
    }

    public async Task<ResumenTecnicoDto> ObtenerResumenAsync(UsuarioActual tecnico, CancellationToken ct = default)
    {
        if (!tecnico.EsTecnico)
            throw new AccesoDenegadoException("Solo los tecnicos tienen resumen de trabajos.");

        var calificaciones = await _usuarios.ObtenerCalificacionesAsync(new[] { tecnico.Id }, ct);
        calificaciones.TryGetValue(tecnico.Id, out var c);

        return new ResumenTecnicoDto
        {
            TrabajosFinalizados = await _solicitudes.ContarFinalizadasDelTecnicoAsync(tecnico.Id, ct),
            ServiciosActivos = await _solicitudes.ContarServiciosActivosAsync(tecnico.Id, ct),
            OfertasPendientes = (await _solicitudes.ListarOfertasEnPendientesDelTecnicoAsync(tecnico.Id, ct)).Count,
            Calificacion = c is null ? null : Math.Round(c.Promedio, 1),
            TotalResenas = c?.Total ?? 0,
            GananciasEstimadas = await _solicitudes.SumarGananciasDelTecnicoAsync(tecnico.Id, ct)
        };
    }

    public async Task<PaginaDto<OfertaEnviadaDto>> ListarOfertasEnviadasAsync(
        UsuarioActual tecnico, int pagina, int tamano, CancellationToken ct = default)
    {
        if (!tecnico.EsTecnico)
            throw new AccesoDenegadoException("Solo los tecnicos tienen ofertas enviadas.");

        (pagina, tamano) = PaginaDto<OfertaEnviadaDto>.Normalizar(pagina, tamano);
        var (items, total) = await _solicitudes.ListarOfertasDelTecnicoAsync(tecnico.Id, pagina, tamano, ct);

        return new PaginaDto<OfertaEnviadaDto>
        {
            Items = items.Select(o => new OfertaEnviadaDto
            {
                OfertaId = o.Id,
                SolicitudId = o.SolicitudId,
                Categoria = o.Solicitud.Categoria,
                Descripcion = o.Solicitud.Descripcion,
                NombreCliente = o.Solicitud.Cliente?.Nombre ?? "Desconocido",
                Precio = o.Precio,
                TiempoEstimado = o.TiempoEstimado,
                FechaCreacion = o.FechaCreacion,
                EstadoSolicitud = o.Solicitud.Estado,
                Resultado = ResultadoDeOferta(o)
            }).ToList(),
            Pagina = pagina,
            Tamano = tamano,
            Total = total
        };
    }

    public static string ResultadoDeOferta(Oferta o) =>
        o.Aceptada ? "Aceptada"
        : o.Solicitud.Estado == EstadosSolicitud.Pendiente ? "Pendiente"
        : "NoSeleccionada";

    /// <summary>"Ana Maria Lopez" -> "Ana L." (en resenas publicas no se muestra el nombre completo).</summary>
    public static string AbreviarNombre(string nombre)
    {
        var partes = (nombre ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length == 0) return "Cliente";
        return partes.Length == 1 ? partes[0] : $"{partes[0]} {char.ToUpperInvariant(partes[^1][0])}.";
    }

    private async Task<Usuario> ObtenerUsuarioAsync(int id, CancellationToken ct) =>
        await _usuarios.ObtenerPorIdAsync(id, ct) is { Eliminado: false } u
            ? u
            : throw new NoEncontradoException("Usuario no encontrado.");
}
