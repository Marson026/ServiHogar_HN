using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ServiHogar.Application;

namespace ServiHogar.Infrastructure.Servicios;

/// <summary>
/// Ruta al archivo JSON de la cuenta de servicio de Firebase
/// (Firebase Console > Configuracion del proyecto > Cuentas de servicio > Generar nueva clave privada).
/// Ese archivo es secreto: no se sube a GitHub.
/// </summary>
public sealed class FirebaseConfiguracion
{
    public string CredencialesRuta { get; set; } = string.Empty;

    public bool EstaConfigurado => !string.IsNullOrWhiteSpace(CredencialesRuta) && File.Exists(CredencialesRuta);
}

/// <summary>Envia notificaciones push con Firebase Cloud Messaging (FCM) a todos los telefonos del usuario.</summary>
public sealed class FcmNotificador : INotificador
{
    private static readonly object Bloqueo = new();

    private readonly FirebaseConfiguracion _config;
    private readonly ServiHogarDbContext _context;
    private readonly ILogger<FcmNotificador> _logger;

    public FcmNotificador(FirebaseConfiguracion config, ServiHogarDbContext context, ILogger<FcmNotificador> logger)
    {
        _config = config;
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// FirebaseApp se crea una sola vez y solo cuando se necesita. Se hace aqui (y no en el constructor)
    /// para que un JSON de credenciales danado solo afecte a las notificaciones y nunca a la operacion principal.
    /// </summary>
    private FirebaseMessaging ObtenerMessaging()
    {
        lock (Bloqueo)
        {
            if (FirebaseApp.DefaultInstance is null)
            {
                FirebaseApp.Create(new AppOptions
                {
                    Credential = CredentialFactory.FromFile<ServiceAccountCredential>(_config.CredencialesRuta).ToGoogleCredential()
                });
            }
        }
        return FirebaseMessaging.DefaultInstance;
    }

    public async Task NotificarAsync(int usuarioId, string titulo, string mensaje,
        IDictionary<string, string>? datos = null, CancellationToken ct = default)
    {
        try
        {
            var tokens = await _context.DispositivosPush
                .Where(d => d.UsuarioId == usuarioId)
                .Select(d => d.Token)
                .ToListAsync(ct);

            if (tokens.Count == 0) return;

            // "Tokens" son los tokens de registro FCM que envia la app (FirebaseMessaging.getToken()).
#pragma warning disable CS0618
            var respuesta = await ObtenerMessaging().SendEachForMulticastAsync(new MulticastMessage
            {
                Tokens = tokens,
                Notification = new Notification { Title = titulo, Body = mensaje },
                Data = new Dictionary<string, string>(datos ?? new Dictionary<string, string>())
                {
                    ["titulo"] = titulo,
                    ["mensaje"] = mensaje
                },
                Android = new AndroidConfig { Priority = Priority.High }
            }, ct);
#pragma warning restore CS0618

            // Si el telefono desinstalo la app, FCM responde "Unregistered": se borra ese token.
            var invalidos = respuesta.Responses
                .Select((r, i) => (r, tokens[i]))
                .Where(x => x.r.Exception?.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument)
                .Select(x => x.Item2)
                .ToList();

            if (invalidos.Count > 0)
            {
                await _context.DispositivosPush.Where(d => invalidos.Contains(d.Token)).ExecuteDeleteAsync(ct);
            }
        }
        catch (Exception ex)
        {
            // Una notificacion fallida nunca debe romper la operacion principal (crear oferta, etc.).
            _logger.LogWarning(ex, "No se pudo enviar la notificacion push al usuario {UsuarioId}.", usuarioId);
        }
    }
}

/// <summary>Se usa cuando Firebase no esta configurado: solo deja la notificacion en el log.</summary>
public sealed class NotificadorSoloRegistro : INotificador
{
    private readonly ILogger<NotificadorSoloRegistro> _logger;

    public NotificadorSoloRegistro(ILogger<NotificadorSoloRegistro> logger) => _logger = logger;

    public Task NotificarAsync(int usuarioId, string titulo, string mensaje,
        IDictionary<string, string>? datos = null, CancellationToken ct = default)
    {
        _logger.LogInformation("[PUSH sin Firebase] Usuario {UsuarioId}: {Titulo} - {Mensaje}", usuarioId, titulo, mensaje);
        return Task.CompletedTask;
    }
}
