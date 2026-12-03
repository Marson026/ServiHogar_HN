using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using ServiHogar.Application;

namespace ServiHogar.Infrastructure.Servicios;

/// <summary>
/// Client IDs de OAuth creados en Google Cloud Console. La app Android pide el id_token usando el
/// Client ID de tipo "Aplicacion web", asi que ese es el que se pone aqui (Google__ClientIds).
/// </summary>
public sealed class GoogleConfiguracion
{
    public string[] ClientIds { get; set; } = Array.Empty<string>();
}

/// <summary>
/// Valida el id_token de Google (OpenID Connect) con la libreria oficial Google.Apis.Auth:
/// descarga las llaves publicas de Google y comprueba firma, emisor (accounts.google.com),
/// audiencia (nuestro Client ID) y expiracion.
/// </summary>
public sealed class GoogleTokenValidator : IGoogleTokenValidator
{
    private readonly GoogleConfiguracion _config;
    private readonly ILogger<GoogleTokenValidator> _logger;

    public GoogleTokenValidator(GoogleConfiguracion config, ILogger<GoogleTokenValidator> logger)
    {
        _config = config;
        _logger = logger;
    }

    public bool EstaConfigurado => _config.ClientIds.Any(id => !string.IsNullOrWhiteSpace(id));

    public async Task<UsuarioGoogle?> ValidarAsync(string idToken, CancellationToken ct = default)
    {
        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = _config.ClientIds.Where(id => !string.IsNullOrWhiteSpace(id)).ToArray()
                });

            return new UsuarioGoogle(payload.Subject, payload.Email, payload.EmailVerified, payload.Name ?? string.Empty);
        }
        catch (InvalidJwtException ex)
        {
            _logger.LogWarning("id_token de Google rechazado: {Motivo}", ex.Message);
            return null;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or System.Text.Json.JsonException or Newtonsoft.Json.JsonException)
        {
            // Token mal formado (no es un JWT valido): se responde 401, nunca 500.
            _logger.LogWarning("id_token de Google con formato invalido: {Tipo}", ex.GetType().Name);
            return null;
        }
    }
}
