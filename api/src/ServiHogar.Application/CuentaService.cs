using ServiHogar.Domain;

namespace ServiHogar.Application;

/// <summary>Datos para eliminar la cuenta desde la app (usuario con sesion iniciada).</summary>
public class EliminarCuentaDto
{
    /// <summary>Contrasena actual. Obligatoria si la cuenta tiene contrasena (no la piden las cuentas solo-Google).</summary>
    public string? Password { get; set; }
}

/// <summary>Datos para eliminar la cuenta desde la pagina web (sin sesion iniciada).</summary>
public class EliminarCuentaWebDto
{
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "El correo es obligatorio.")]
    [System.ComponentModel.DataAnnotations.EmailAddress(ErrorMessage = "El correo no tiene un formato valido.")]
    public string Correo { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "La contrasena es obligatoria.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Eliminacion de cuenta (requisito de Google Play: desde la app y desde la web).
///
/// Que se hace:
///  - Se bloquea si el usuario tiene un servicio en curso (Aceptada, En camino, En proceso).
///  - Se cancelan sus solicitudes pendientes y se retiran sus ofertas en solicitudes pendientes.
///  - Se borran sus documentos (DNI, constancia), sesiones, telefonos registrados y vinculo con Google.
///  - Se anonimiza el registro: nombre, correo y contrasena se eliminan. Las solicitudes terminadas y
///    las resenas se conservan como "Usuario eliminado" para no alterar el historial de otras personas.
/// </summary>
public class CuentaService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly ITokenRepository _tokens;
    private readonly IDispositivoRepository _dispositivos;
    private readonly ISolicitudRepository _solicitudes;
    private readonly IArchivoRepository _archivos;
    private readonly IAlmacenamientoArchivos _almacenamiento;
    private readonly IUnidadDeTrabajo _unidad;
    private readonly IPasswordHasher _hasher;
    private readonly TimeProvider _reloj;

    public CuentaService(
        IUsuarioRepository usuarios, ITokenRepository tokens, IDispositivoRepository dispositivos,
        ISolicitudRepository solicitudes, IArchivoRepository archivos, IAlmacenamientoArchivos almacenamiento,
        IUnidadDeTrabajo unidad, IPasswordHasher hasher, TimeProvider reloj)
    {
        _usuarios = usuarios;
        _tokens = tokens;
        _dispositivos = dispositivos;
        _solicitudes = solicitudes;
        _archivos = archivos;
        _almacenamiento = almacenamiento;
        _unidad = unidad;
        _hasher = hasher;
        _reloj = reloj;
    }

    private DateTime Ahora => _reloj.GetUtcNow().UtcDateTime;

    /// <summary>Desde la app: el usuario ya inicio sesion; si tiene contrasena debe confirmarla.</summary>
    public async Task EliminarAsync(int usuarioId, EliminarCuentaDto dto, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObtenerPorIdAsync(usuarioId, ct)
            ?? throw new NoEncontradoException("Usuario no encontrado.");

        if (usuario.TienePassword &&
            (string.IsNullOrEmpty(dto.Password) || !_hasher.Verificar(dto.Password, usuario.PasswordHash)))
        {
            // 400 (y no 401) para que la app no lo confunda con una sesion vencida.
            throw new ValidacionException("Password", "La contrasena no es correcta.");
        }

        await EliminarUsuarioAsync(usuario, ct);
    }

    /// <summary>Desde la pagina web: se identifica con correo y contrasena.</summary>
    public async Task EliminarDesdeWebAsync(EliminarCuentaWebDto dto, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObtenerPorCorreoAsync(dto.Correo.Trim().ToLowerInvariant(), ct);
        if (usuario is null || usuario.Eliminado || !usuario.TienePassword || !_hasher.Verificar(dto.Password, usuario.PasswordHash))
            throw new NoAutorizadoException("Correo o contrasena incorrectos.");

        await EliminarUsuarioAsync(usuario, ct);
    }

    private async Task EliminarUsuarioAsync(Usuario usuario, CancellationToken ct)
    {
        if (usuario.Eliminado)
            throw new ReglaNegocioException("Esta cuenta ya fue eliminada.");

        if (usuario.Rol == Roles.Admin)
            throw new ReglaNegocioException("Un administrador no puede eliminar su cuenta desde aqui.");

        if (await _solicitudes.ContarServiciosActivosAsync(usuario.Id, ct) > 0)
            throw new ReglaNegocioException(
                "Tienes un servicio en curso. Finalizalo o cancelalo antes de eliminar tu cuenta.");

        // Solicitudes pendientes del cliente: se cancelan (quedan en el historial).
        foreach (var solicitud in await _solicitudes.ListarPendientesDelClienteAsync(usuario.Id, ct))
            solicitud.Cancelar(Roles.Cliente, usuario.Id, "El cliente elimino su cuenta.", Ahora);

        // Ofertas del tecnico en solicitudes que siguen pendientes: se retiran.
        foreach (var oferta in await _solicitudes.ListarOfertasEnPendientesDelTecnicoAsync(usuario.Id, ct))
            _solicitudes.EliminarOferta(oferta);

        // Documentos de verificacion (DNI y constancia): se borran del disco y de la base de datos.
        foreach (var documento in usuario.Documentos.ToList())
        {
            await _almacenamiento.EliminarAsync(documento.RutaRelativa, ct);
            usuario.Documentos.Remove(documento);
            _archivos.Eliminar(documento);
        }

        // Foto de perfil.
        if (usuario.FotoPerfilId is int fotoId && await _archivos.ObtenerPorIdAsync(fotoId, ct) is { } foto)
        {
            await _almacenamiento.EliminarAsync(foto.RutaRelativa, ct);
            _archivos.Eliminar(foto);
        }

        await _tokens.RevocarTodosAsync(usuario.Id, Ahora, ct);
        await _dispositivos.EliminarDeUsuarioAsync(usuario.Id, ct);
        await _usuarios.EliminarProveedoresAsync(usuario.Id, ct);

        usuario.Anonimizar(Ahora);
        await _unidad.GuardarCambiosAsync(ct);
    }
}
