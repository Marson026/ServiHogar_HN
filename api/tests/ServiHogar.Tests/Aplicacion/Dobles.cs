using Moq;
using ServiHogar.Application;

namespace ServiHogar.Tests.Aplicacion;

/// <summary>Reloj fijo para que las pruebas no dependan de la hora real.</summary>
public sealed class RelojFijo : TimeProvider
{
    public static readonly DateTimeOffset Momento = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Momento;
}

/// <summary>
/// Crea los servicios de Aplicacion con dobles (mocks) de todos sus repositorios y servicios externos.
/// Cada prueba configura solo lo que necesita con Setup(...) y verifica con Verify(...).
/// </summary>
public sealed class Dobles
{
    public Mock<IUsuarioRepository> Usuarios { get; } = new();
    public Mock<ITokenRepository> Tokens { get; } = new();
    public Mock<IDispositivoRepository> Dispositivos { get; } = new();
    public Mock<ISolicitudRepository> Solicitudes { get; } = new();
    public Mock<ICategoriaRepository> Categorias { get; } = new();
    public Mock<IArchivoRepository> Archivos { get; } = new();
    public Mock<IUnidadDeTrabajo> Unidad { get; } = new();
    public Mock<IPasswordHasher> Hasher { get; } = new();
    public Mock<ITokenService> TokenService { get; } = new();
    public Mock<IEmailSender> Email { get; } = new();
    public Mock<IGoogleTokenValidator> Google { get; } = new();
    public Mock<INotificador> Notificador { get; } = new();
    public Mock<IAlmacenamientoArchivos> Almacenamiento { get; } = new();
    public TimeProvider Reloj { get; } = new RelojFijo();

    public Dobles()
    {
        // Comportamiento simple y predecible del servicio de tokens.
        TokenService.Setup(t => t.CalcularHash(It.IsAny<string>())).Returns<string>(v => "HASH:" + v);
        TokenService.Setup(t => t.GenerarTokenAleatorio()).Returns("refresh-nuevo");
        TokenService.Setup(t => t.GenerarCodigoNumerico(6)).Returns("123456");
        TokenService.Setup(t => t.GenerarAccessToken(It.IsAny<ServiHogar.Domain.Usuario>()))
            .Returns(new TokenAcceso("jwt-de-prueba", RelojFijo.Momento.UtcDateTime.AddMinutes(30)));
        Hasher.Setup(h => h.Hash(It.IsAny<string>())).Returns<string>(p => "bcrypt:" + p);
        Hasher.Setup(h => h.Verificar(It.IsAny<string>(), It.IsAny<string>())).Returns<string, string>((p, hash) => hash == "bcrypt:" + p);
        Usuarios.Setup(u => u.ObtenerCalificacionesAsync(It.IsAny<IEnumerable<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, CalificacionTecnico>());
    }

    public AuthService Auth() => new(Usuarios.Object, Tokens.Object, Dispositivos.Object, Unidad.Object,
        Hasher.Object, TokenService.Object, Email.Object, Google.Object, new ConfiguracionAuth(), Reloj);

    public ArchivoService ArchivoService() => new(Archivos.Object, Almacenamiento.Object, Reloj);

    public SolicitudService Solicitud() => new(Solicitudes.Object, Usuarios.Object, Categorias.Object,
        Unidad.Object, ArchivoService(), Notificador.Object, Reloj);

    public CuentaService Cuenta() => new(Usuarios.Object, Tokens.Object, Dispositivos.Object, Solicitudes.Object,
        Archivos.Object, Almacenamiento.Object, Unidad.Object, Hasher.Object, Reloj);

    public TecnicoService Tecnico() => new(Usuarios.Object, Archivos.Object, Unidad.Object,
        ArchivoService(), Almacenamiento.Object, Notificador.Object);

    public PerfilService Perfil() => new(Usuarios.Object, Solicitudes.Object, Archivos.Object,
        ArchivoService(), Almacenamiento.Object, Hasher.Object, Unidad.Object);
}
