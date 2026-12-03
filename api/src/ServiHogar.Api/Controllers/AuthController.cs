using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ServiHogar.Application;

namespace ServiHogar.Api.Controllers;

/// <summary>
/// Autenticacion. Los endpoints publicos tienen limite de peticiones por IP ("auth")
/// para frenar ataques de fuerza bruta.
/// </summary>
[Route("api/auth")]
[EnableRateLimiting("auth")]
public class AuthController : ControladorBase
{
    private readonly AuthService _authService;
    private readonly CuentaService _cuentaService;
    private readonly PerfilService _perfil;
    private const long LimiteFoto = 6 * 1024 * 1024;

    public AuthController(AuthService authService, CuentaService cuentaService, PerfilService perfil)
    {
        _authService = authService;
        _cuentaService = cuentaService;
        _perfil = perfil;
    }

    /// <summary>Registro con correo y contrasena (rol Cliente o Tecnico). Envia un codigo al correo.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<MensajeRespuestaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Registrar([FromBody] RegistroDto dto, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _authService.RegistrarAsync(dto, ct));

    /// <summary>Confirma el correo con el codigo de 6 digitos.</summary>
    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<ActionResult<MensajeRespuestaDto>> VerificarCorreo([FromBody] VerificarCorreoDto dto, CancellationToken ct) =>
        Ok(await _authService.VerificarCorreoAsync(dto, ct));

    /// <summary>Envia un nuevo codigo de verificacion.</summary>
    [HttpPost("resend-code")]
    [AllowAnonymous]
    public async Task<ActionResult<MensajeRespuestaDto>> ReenviarCodigo([FromBody] CorreoDto dto, CancellationToken ct) =>
        Ok(await _authService.ReenviarCodigoAsync(dto, ct));

    /// <summary>Inicia sesion. Devuelve access token (JWT) y refresh token.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginDto dto, CancellationToken ct) =>
        Ok(await _authService.LoginAsync(dto, ct));

    /// <summary>Recibe el id_token de Google, lo valida y devuelve tokens propios de ServiHogar.</summary>
    [HttpPost("google")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> Google([FromBody] GoogleLoginDto dto, CancellationToken ct) =>
        Ok(await _authService.LoginConGoogleAsync(dto, ct));

    /// <summary>Cambia un refresh token valido por un nuevo par de tokens (rotacion).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> Refrescar([FromBody] RefreshDto dto, CancellationToken ct) =>
        Ok(await _authService.RefrescarAsync(dto, ct));

    /// <summary>Envia una clave temporal al correo para restablecer la contrasena.</summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<ActionResult<MensajeRespuestaDto>> OlvidePassword([FromBody] CorreoDto dto, CancellationToken ct) =>
        Ok(await _authService.OlvidePasswordAsync(dto, ct));

    /// <summary>Cambia la contrasena usando la clave temporal recibida por correo.</summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<ActionResult<MensajeRespuestaDto>> RestablecerPassword([FromBody] RestablecerPasswordDto dto, CancellationToken ct) =>
        Ok(await _authService.RestablecerPasswordAsync(dto, ct));

    /// <summary>Cierra la sesion: revoca el refresh token en el servidor.</summary>
    [HttpPost("logout")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutDto dto, CancellationToken ct)
    {
        await _authService.CerrarSesionAsync(dto, UsuarioActual.Id, ct);
        return NoContent();
    }

    /// <summary>
    /// Elimina la cuenta del usuario que inicio sesion (requisito de Google Play).
    /// Si la cuenta tiene contrasena, hay que enviarla para confirmar.
    /// </summary>
    [HttpDelete("me")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> EliminarCuenta([FromBody] EliminarCuentaDto dto, CancellationToken ct)
    {
        await _cuentaService.EliminarAsync(UsuarioActual.Id, dto, ct);
        return NoContent();
    }

    /// <summary>Elimina la cuenta desde la pagina web /eliminar-cuenta.html (correo + contrasena).</summary>
    [HttpPost("eliminar-cuenta")]
    [AllowAnonymous]
    public async Task<ActionResult<MensajeRespuestaDto>> EliminarCuentaWeb([FromBody] EliminarCuentaWebDto dto, CancellationToken ct)
    {
        await _cuentaService.EliminarDesdeWebAsync(dto, ct);
        return Ok(new MensajeRespuestaDto("Tu cuenta y tus datos personales fueron eliminados."));
    }

    /// <summary>Datos del usuario que inicio sesion.</summary>
    [HttpGet("me")]
    [Authorize]
    [DisableRateLimiting]
    public async Task<ActionResult<UsuarioDto>> Perfil(CancellationToken ct) =>
        Ok(await _authService.ObtenerPerfilAsync(UsuarioActual.Id, ct));

    /// <summary>Edita los datos basicos del perfil (nombre, telefono, direccion, avatar; tecnicos: oficios, "sobre mi" y disponibilidad).</summary>
    [HttpPut("me")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UsuarioDto>> ActualizarPerfil([FromBody] ActualizarPerfilDto dto, CancellationToken ct) =>
        Ok(await _perfil.ActualizarAsync(UsuarioActual.Id, dto, ct));

    /// <summary>Sube o reemplaza la foto de perfil (multipart, campo "foto").</summary>
    [HttpPost("me/foto")]
    [Authorize]
    [DisableRateLimiting]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteFoto)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteFoto)]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UsuarioDto>> SubirFoto(IFormFile? foto, CancellationToken ct) =>
        Ok(await _perfil.SubirFotoAsync(UsuarioActual.Id, AArchivo(foto), ct));

    /// <summary>Quita la foto de perfil (se usara el avatar o las iniciales).</summary>
    [HttpDelete("me/foto")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UsuarioDto>> EliminarFoto(CancellationToken ct) =>
        Ok(await _perfil.EliminarFotoAsync(UsuarioActual.Id, ct));

    /// <summary>Cambia la contrasena (pide la actual si la cuenta ya tiene una).</summary>
    [HttpPost("cambiar-password")]
    [Authorize]
    [ProducesResponseType<MensajeRespuestaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MensajeRespuestaDto>> CambiarPassword([FromBody] CambiarPasswordDto dto, CancellationToken ct)
    {
        await _perfil.CambiarPasswordAsync(UsuarioActual.Id, dto, ct);
        return Ok(new MensajeRespuestaDto("Tu contrasena fue actualizada."));
    }
}

/// <summary>Registro del token de notificaciones push (FCM) del telefono.</summary>
[Route("api/dispositivos")]
[Authorize]
public class DispositivosController : ControladorBase
{
    private readonly AuthService _authService;

    public DispositivosController(AuthService authService) => _authService = authService;

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Registrar([FromBody] RegistrarDispositivoDto dto, CancellationToken ct)
    {
        await _authService.RegistrarDispositivoAsync(UsuarioActual.Id, dto, ct);
        return NoContent();
    }
}
