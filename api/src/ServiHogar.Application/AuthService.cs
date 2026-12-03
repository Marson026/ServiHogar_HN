using System.Net;
using ServiHogar.Domain;

namespace ServiHogar.Application;

/// <summary>
/// Casos de uso de autenticacion: registro con verificacion de correo, login, refresh token,
/// cierre de sesion, recuperacion de contrasena e inicio de sesion con Google.
///
/// Flujo de tokens:
///  1. Login (o Google) devuelve un access token JWT corto (30 min) y un refresh token largo (7 dias).
///  2. La app usa el access token en "Authorization: Bearer ...".
///  3. Cuando vence, la app llama a /refresh: el refresh token viejo se revoca y se entregan dos nuevos
///     (rotacion). Si alguien reutiliza un refresh token ya revocado, se revocan TODOS los de ese usuario.
///  4. Logout revoca el refresh token en el servidor.
/// </summary>
public class AuthService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly ITokenRepository _tokens;
    private readonly IDispositivoRepository _dispositivos;
    private readonly IUnidadDeTrabajo _unidad;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokenService;
    private readonly IEmailSender _email;
    private readonly IGoogleTokenValidator _google;
    private readonly ConfiguracionAuth _config;
    private readonly TimeProvider _reloj;

    public AuthService(
        IUsuarioRepository usuarios,
        ITokenRepository tokens,
        IDispositivoRepository dispositivos,
        IUnidadDeTrabajo unidad,
        IPasswordHasher hasher,
        ITokenService tokenService,
        IEmailSender email,
        IGoogleTokenValidator google,
        ConfiguracionAuth config,
        TimeProvider reloj)
    {
        _usuarios = usuarios;
        _tokens = tokens;
        _dispositivos = dispositivos;
        _unidad = unidad;
        _hasher = hasher;
        _tokenService = tokenService;
        _email = email;
        _google = google;
        _config = config;
        _reloj = reloj;
    }

    private DateTime Ahora => _reloj.GetUtcNow().UtcDateTime;

    // ------------------------------------------------------------------ Registro

    public async Task<MensajeRespuestaDto> RegistrarAsync(RegistroDto dto, CancellationToken ct = default)
    {
        var errores = new Dictionary<string, string[]>();
        if (!Roles.EsRegistrable(dto.Rol))
            errores["Rol"] = new[] { "Solo puedes registrarte como Cliente o Tecnico." };

        var errorPassword = ValidarFortalezaPassword(dto.Password);
        if (errorPassword is not null)
            errores["Password"] = new[] { errorPassword };

        ValidacionException.LanzarSiHayErrores(errores);

        var correo = NormalizarCorreo(dto.Correo);
        if (await _usuarios.ExisteCorreoAsync(correo, ct))
            throw new ReglaNegocioException("El correo ya esta registrado.");

        var usuario = new Usuario
        {
            Nombre = dto.Nombre.Trim(),
            Correo = correo,
            PasswordHash = _hasher.Hash(dto.Password),
            Rol = dto.Rol,
            EstadoVerificacion = dto.Rol == Roles.Tecnico
                ? EstadosVerificacion.Pendiente
                : EstadosVerificacion.Aprobado,
            CorreoVerificado = false,
            FechaRegistro = Ahora
        };
        _usuarios.Agregar(usuario);
        await _unidad.GuardarCambiosAsync(ct);

        await EnviarCodigoVerificacionAsync(usuario, ct);
        return new MensajeRespuestaDto("Te enviamos un codigo de 6 digitos a tu correo para verificar tu cuenta.");
    }

    public async Task<MensajeRespuestaDto> VerificarCorreoAsync(VerificarCorreoDto dto, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObtenerPorCorreoAsync(NormalizarCorreo(dto.Correo), ct)
            ?? throw new ValidacionException("Codigo", "El codigo no es valido o ya vencio.");

        if (usuario.CorreoVerificado)
            return new MensajeRespuestaDto("Tu correo ya estaba verificado. Ya puedes iniciar sesion.");

        await ConsumirCodigoAsync(usuario.Id, TiposCodigo.VerificarCorreo, dto.Codigo, "Codigo", ct);

        usuario.CorreoVerificado = true;
        await _unidad.GuardarCambiosAsync(ct);
        return new MensajeRespuestaDto("Correo verificado. Ya puedes iniciar sesion.");
    }

    public async Task<MensajeRespuestaDto> ReenviarCodigoAsync(CorreoDto dto, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObtenerPorCorreoAsync(NormalizarCorreo(dto.Correo), ct);

        // Respuesta identica exista o no la cuenta: asi no se revela que correos estan registrados.
        if (usuario is not null && !usuario.CorreoVerificado)
        {
            await EnviarCodigoVerificacionAsync(usuario, ct);
        }

        return new MensajeRespuestaDto("Si la cuenta existe y no esta verificada, te enviamos un nuevo codigo.");
    }

    // ------------------------------------------------------------------ Login / tokens

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObtenerPorCorreoAsync(NormalizarCorreo(dto.Correo), ct);

        // Mismo mensaje si el correo no existe o si la contrasena es incorrecta.
        if (usuario is null || !usuario.TienePassword || !_hasher.Verificar(dto.Password, usuario.PasswordHash))
            throw new NoAutorizadoException("Correo o contrasena incorrectos.");

        if (!usuario.CorreoVerificado)
            throw new AccesoDenegadoException(
                "Debes verificar tu correo antes de iniciar sesion.", CodigosError.CorreoNoVerificado);

        return await EmitirTokensAsync(usuario, ct);
    }

    public async Task<AuthResponseDto> RefrescarAsync(RefreshDto dto, CancellationToken ct = default)
    {
        var token = await _tokens.ObtenerRefreshTokenAsync(_tokenService.CalcularHash(dto.RefreshToken), ct)
            ?? throw new NoAutorizadoException("La sesion no es valida. Inicia sesion de nuevo.", CodigosError.RefreshTokenInvalido);

        if (token.FechaRevocacion is not null)
        {
            // Reutilizar un token ya revocado indica que pudo ser robado: se cierran todas las sesiones.
            await _tokens.RevocarTodosAsync(token.UsuarioId, Ahora, ct);
            await _unidad.GuardarCambiosAsync(ct);
            throw new NoAutorizadoException("La sesion fue cerrada por seguridad. Inicia sesion de nuevo.", CodigosError.RefreshTokenInvalido);
        }

        if (!token.EstaActivo(Ahora))
            throw new NoAutorizadoException("La sesion expiro. Inicia sesion de nuevo.", CodigosError.RefreshTokenInvalido);

        token.Revocar(Ahora);
        return await EmitirTokensAsync(token.Usuario, ct);
    }

    public async Task CerrarSesionAsync(LogoutDto dto, int usuarioId, CancellationToken ct = default)
    {
        var token = await _tokens.ObtenerRefreshTokenAsync(_tokenService.CalcularHash(dto.RefreshToken), ct);
        if (token is not null && token.UsuarioId == usuarioId)
        {
            token.Revocar(Ahora);
        }

        if (!string.IsNullOrWhiteSpace(dto.TokenDispositivo))
        {
            var dispositivo = await _dispositivos.ObtenerPorTokenAsync(dto.TokenDispositivo, ct);
            if (dispositivo is not null && dispositivo.UsuarioId == usuarioId)
                _dispositivos.Eliminar(dispositivo);
        }

        await _unidad.GuardarCambiosAsync(ct);
    }

    // ------------------------------------------------------------------ Recuperar contrasena

    public async Task<MensajeRespuestaDto> OlvidePasswordAsync(CorreoDto dto, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObtenerPorCorreoAsync(NormalizarCorreo(dto.Correo), ct);

        if (usuario is not null && await PuedeEnviarCodigoAsync(usuario.Id, TiposCodigo.RecuperarPassword, ct))
        {
            var clave = _tokenService.GenerarClaveTemporal(8);
            await GuardarCodigoAsync(usuario.Id, TiposCodigo.RecuperarPassword, clave, ct);

            await _email.EnviarAsync(usuario.Correo, "ServiHogar HN - Clave temporal",
                Plantilla(usuario.Nombre,
                    "Recibimos una solicitud para restablecer tu contrasena. Usa esta clave temporal en la app:",
                    clave,
                    $"La clave vence en {_config.CodigoMinutos} minutos. Si no fuiste tu, ignora este correo."),
                ct);
        }

        return new MensajeRespuestaDto("Si el correo esta registrado, te enviamos una clave temporal.");
    }

    public async Task<MensajeRespuestaDto> RestablecerPasswordAsync(RestablecerPasswordDto dto, CancellationToken ct = default)
    {
        var errorPassword = ValidarFortalezaPassword(dto.NuevaPassword);
        if (errorPassword is not null)
            throw new ValidacionException("NuevaPassword", errorPassword);

        var usuario = await _usuarios.ObtenerPorCorreoAsync(NormalizarCorreo(dto.Correo), ct)
            ?? throw new ValidacionException("ClaveTemporal", "La clave temporal no es valida o ya vencio.");

        await ConsumirCodigoAsync(usuario.Id, TiposCodigo.RecuperarPassword,
            dto.ClaveTemporal.Trim().ToUpperInvariant(), "ClaveTemporal", ct);

        usuario.PasswordHash = _hasher.Hash(dto.NuevaPassword);
        usuario.CorreoVerificado = true; // recibio la clave en su correo, asi que el correo es suyo

        // Al cambiar la contrasena se cierran todas las sesiones abiertas.
        await _tokens.RevocarTodosAsync(usuario.Id, Ahora, ct);
        await _unidad.GuardarCambiosAsync(ct);

        return new MensajeRespuestaDto("Contrasena actualizada. Ya puedes iniciar sesion.");
    }

    // ------------------------------------------------------------------ Google (OAuth 2.0 / OpenID Connect)

    public async Task<AuthResponseDto> LoginConGoogleAsync(GoogleLoginDto dto, CancellationToken ct = default)
    {
        if (!_google.EstaConfigurado)
            throw new ServicioNoDisponibleException("El inicio de sesion con Google no esta configurado en el servidor.");

        var datos = await _google.ValidarAsync(dto.IdToken, ct)
            ?? throw new NoAutorizadoException("El token de Google no es valido.");

        if (!datos.CorreoVerificado)
            throw new NoAutorizadoException("Tu correo de Google no esta verificado.");

        // 1) Ya inicio sesion antes con esta cuenta de Google.
        var usuario = await _usuarios.ObtenerPorProveedorAsync(ProveedorExterno.Google, datos.IdExterno, ct);

        if (usuario is null)
        {
            var correo = NormalizarCorreo(datos.Correo);

            // 2) Ya tenia cuenta con correo y contrasena: se vincula Google a esa cuenta.
            usuario = await _usuarios.ObtenerPorCorreoAsync(correo, ct);

            // 3) Es nuevo: se crea la cuenta (sin contrasena).
            if (usuario is null)
            {
                var rol = Roles.EsRegistrable(dto.Rol) ? dto.Rol! : Roles.Cliente;
                usuario = new Usuario
                {
                    Nombre = string.IsNullOrWhiteSpace(datos.Nombre) ? correo : datos.Nombre.Trim(),
                    Correo = correo,
                    Rol = rol,
                    EstadoVerificacion = rol == Roles.Tecnico ? EstadosVerificacion.Pendiente : EstadosVerificacion.Aprobado,
                    FechaRegistro = Ahora
                };
                _usuarios.Agregar(usuario);
            }

            usuario.ProveedoresExternos.Add(new ProveedorExterno
            {
                Proveedor = ProveedorExterno.Google,
                IdExterno = datos.IdExterno,
                FechaVinculacion = Ahora,
                Usuario = usuario
            });
        }

        usuario.CorreoVerificado = true;
        await _unidad.GuardarCambiosAsync(ct);
        return await EmitirTokensAsync(usuario, ct);
    }

    // ------------------------------------------------------------------ Perfil y dispositivos

    public async Task<UsuarioDto> ObtenerPerfilAsync(int usuarioId, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObtenerPorIdAsync(usuarioId, ct)
            ?? throw new NoEncontradoException("Usuario no encontrado.");
        return Mapeo.Usuario(usuario);
    }

    public async Task RegistrarDispositivoAsync(int usuarioId, RegistrarDispositivoDto dto, CancellationToken ct = default)
    {
        var existente = await _dispositivos.ObtenerPorTokenAsync(dto.Token, ct);
        if (existente is not null)
        {
            // El mismo telefono ahora lo usa otra cuenta.
            existente.UsuarioId = usuarioId;
            existente.FechaRegistro = Ahora;
        }
        else
        {
            _dispositivos.Agregar(new DispositivoPush { UsuarioId = usuarioId, Token = dto.Token, FechaRegistro = Ahora });
        }

        await _unidad.GuardarCambiosAsync(ct);
    }

    // ------------------------------------------------------------------ Ayudantes privados

    private async Task<AuthResponseDto> EmitirTokensAsync(Usuario usuario, CancellationToken ct)
    {
        var acceso = _tokenService.GenerarAccessToken(usuario);
        var refresh = _tokenService.GenerarTokenAleatorio();
        var expiracionRefresh = Ahora.AddDays(_config.RefreshTokenDias);

        _tokens.AgregarRefreshToken(new RefreshToken
        {
            UsuarioId = usuario.Id,
            Usuario = usuario,
            TokenHash = _tokenService.CalcularHash(refresh),
            FechaCreacion = Ahora,
            FechaExpiracion = expiracionRefresh
        });
        await _unidad.GuardarCambiosAsync(ct);

        return new AuthResponseDto
        {
            AccessToken = acceso.Token,
            AccessTokenExpiracion = acceso.Expiracion,
            RefreshToken = refresh,
            RefreshTokenExpiracion = expiracionRefresh,
            Usuario = Mapeo.Usuario(usuario)
        };
    }

    private async Task EnviarCodigoVerificacionAsync(Usuario usuario, CancellationToken ct)
    {
        if (!await PuedeEnviarCodigoAsync(usuario.Id, TiposCodigo.VerificarCorreo, ct))
            throw new ReglaNegocioException("Pediste demasiados codigos. Intenta de nuevo en una hora.");

        var codigo = _tokenService.GenerarCodigoNumerico(6);
        await GuardarCodigoAsync(usuario.Id, TiposCodigo.VerificarCorreo, codigo, ct);

        await _email.EnviarAsync(usuario.Correo, "ServiHogar HN - Verifica tu correo",
            Plantilla(usuario.Nombre, "Tu codigo para verificar tu cuenta es:", codigo,
                $"El codigo vence en {_config.CodigoMinutos} minutos."),
            ct);
    }

    private async Task<bool> PuedeEnviarCodigoAsync(int usuarioId, string tipo, CancellationToken ct) =>
        await _tokens.ContarCodigosDesdeAsync(usuarioId, tipo, Ahora.AddHours(-1), ct) < _config.CodigosMaximosPorHora;

    private async Task GuardarCodigoAsync(int usuarioId, string tipo, string valor, CancellationToken ct)
    {
        await _tokens.InvalidarCodigosAsync(usuarioId, tipo, ct);
        _tokens.AgregarCodigo(new CodigoVerificacion
        {
            UsuarioId = usuarioId,
            Tipo = tipo,
            CodigoHash = _tokenService.CalcularHash(valor),
            FechaCreacion = Ahora,
            FechaExpiracion = Ahora.AddMinutes(_config.CodigoMinutos)
        });
        await _unidad.GuardarCambiosAsync(ct);
    }

    /// <summary>Comprueba el codigo y lo marca como usado. Cuenta los intentos fallidos (maximo 5).</summary>
    private async Task ConsumirCodigoAsync(int usuarioId, string tipo, string valor, string campo, CancellationToken ct)
    {
        var codigo = await _tokens.ObtenerUltimoCodigoAsync(usuarioId, tipo, ct);
        if (codigo is null || !codigo.EstaVigente(Ahora))
            throw new ValidacionException(campo, "El codigo no es valido o ya vencio. Solicita uno nuevo.");

        if (codigo.CodigoHash != _tokenService.CalcularHash(valor))
        {
            codigo.Intentos++;
            await _unidad.GuardarCambiosAsync(ct);
            throw new ValidacionException(campo, "El codigo es incorrecto.");
        }

        codigo.Usado = true;
    }

    public static string? ValidarFortalezaPassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8)
            return "La contrasena debe tener al menos 8 caracteres.";
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            return "La contrasena debe tener al menos una letra y un numero.";
        return null;
    }

    private static string NormalizarCorreo(string correo) => correo.Trim().ToLowerInvariant();

    private static string Plantilla(string nombre, string intro, string codigo, string nota) => $"""
        <div style="font-family:Arial,sans-serif;max-width:480px">
          <h2 style="color:#1565C0">ServiHogar HN</h2>
          <p>Hola {WebUtility.HtmlEncode(nombre)},</p>
          <p>{intro}</p>
          <p style="font-size:28px;font-weight:bold;letter-spacing:4px">{codigo}</p>
          <p style="color:#666">{nota}</p>
        </div>
        """;
}
