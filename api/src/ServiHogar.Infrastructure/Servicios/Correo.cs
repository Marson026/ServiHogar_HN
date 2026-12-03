using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using ServiHogar.Application;

namespace ServiHogar.Infrastructure.Servicios;

/// <summary>
/// Datos del servidor SMTP. Con Gmail: Host smtp.gmail.com, Puerto 587, Usuario = la cuenta de Gmail
/// y Password = una "contrasena de aplicacion" (no la contrasena normal). Van en variables de entorno.
/// </summary>
public sealed class CorreoConfiguracion
{
    public string Host { get; set; } = string.Empty;
    public int Puerto { get; set; } = 587;
    public string Usuario { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Remitente { get; set; } = string.Empty;
    public string NombreRemitente { get; set; } = "ServiHogar HN";

    public bool EstaConfigurado =>
        !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(Usuario) && !string.IsNullOrWhiteSpace(Password);
}

/// <summary>Envia correos reales por SMTP con TLS.</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly CorreoConfiguracion _config;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(CorreoConfiguracion config, ILogger<SmtpEmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task EnviarAsync(string para, string asunto, string cuerpoHtml, CancellationToken ct = default)
    {
        var remitente = string.IsNullOrWhiteSpace(_config.Remitente) ? _config.Usuario : _config.Remitente;

        using var mensaje = new MailMessage
        {
            From = new MailAddress(remitente, _config.NombreRemitente),
            Subject = asunto,
            Body = cuerpoHtml,
            IsBodyHtml = true
        };
        mensaje.To.Add(para);

        using var cliente = new SmtpClient(_config.Host, _config.Puerto)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(_config.Usuario, _config.Password)
        };

        try
        {
            await cliente.SendMailAsync(mensaje, ct);
            _logger.LogInformation("Correo '{Asunto}' enviado.", asunto);
        }
        catch (SmtpException ex)
        {
            _logger.LogError(ex, "No se pudo enviar el correo '{Asunto}'.", asunto);
            throw new ServicioNoDisponibleException("No se pudo enviar el correo. Intenta mas tarde.");
        }
    }
}

/// <summary>
/// Se usa en desarrollo cuando no hay SMTP configurado: escribe el correo en la consola del servidor
/// para poder copiar el codigo y probar el flujo completo sin credenciales.
/// </summary>
public sealed class ConsolaEmailSender : IEmailSender
{
    private readonly ILogger<ConsolaEmailSender> _logger;

    public ConsolaEmailSender(ILogger<ConsolaEmailSender> logger) => _logger = logger;

    public Task EnviarAsync(string para, string asunto, string cuerpoHtml, CancellationToken ct = default)
    {
        var texto = System.Text.RegularExpressions.Regex.Replace(cuerpoHtml, "<[^>]+>", " ");
        texto = System.Text.RegularExpressions.Regex.Replace(texto, @"\s+", " ").Trim();
        _logger.LogWarning("[CORREO DE PRUEBA - SMTP no configurado] Para: {Para} | {Asunto} | {Texto}", para, asunto, texto);
        return Task.CompletedTask;
    }
}
