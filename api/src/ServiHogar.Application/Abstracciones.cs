using ServiHogar.Domain;

namespace ServiHogar.Application;

// =====================================================================================
// Interfaces (puertos) que la capa de Aplicacion NECESITA y que la capa de Infraestructura
// IMPLEMENTA. Gracias a esto los servicios no conocen Entity Framework, BCrypt, JWT, SMTP,
// Google ni Firebase: solo conocen estas interfaces (principio de Inversion de Dependencias).
// En las pruebas unitarias se reemplazan por "mocks" con Moq.
// =====================================================================================

/// <summary>Usuario que hace la peticion (sale de los claims del JWT).</summary>
public sealed record UsuarioActual(int Id, string Rol)
{
    public bool EsAdmin => Rol == Roles.Admin;
    public bool EsCliente => Rol == Roles.Cliente;
    public bool EsTecnico => Rol == Roles.Tecnico;
}

/// <summary>Archivo recibido en una peticion multipart, sin depender de IFormFile (ASP.NET).</summary>
public sealed record ArchivoEntrada(string NombreOriginal, string ContentType, long TamanoBytes, Func<Stream> AbrirLectura);

public sealed record TokenAcceso(string Token, DateTime Expiracion);

public sealed record UsuarioGoogle(string IdExterno, string Correo, bool CorreoVerificado, string Nombre);

public sealed record CalificacionTecnico(double Promedio, int Total);

/// <summary>Resena de un tecnico con el nombre del cliente que la escribio (perfil publico).</summary>
public sealed record ResenaTecnico(int Calificacion, string Comentario, DateTime Fecha, string NombreCliente);

// ---------------------------- Persistencia ----------------------------

/// <summary>Confirma en la base de datos todos los cambios hechos por los repositorios en la peticion.</summary>
public interface IUnidadDeTrabajo
{
    Task GuardarCambiosAsync(CancellationToken ct = default);
}

public interface IUsuarioRepository
{
    Task<bool> ExisteCorreoAsync(string correo, CancellationToken ct = default);
    Task<Usuario?> ObtenerPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<int>> ListarIdsAdminsAsync(CancellationToken ct = default);
    Task<Usuario?> ObtenerPorCorreoAsync(string correo, CancellationToken ct = default);
    Task<Usuario?> ObtenerPorProveedorAsync(string proveedor, string idExterno, CancellationToken ct = default);
    void Agregar(Usuario usuario);
    Task<(IReadOnlyList<Usuario> Items, int Total)> ListarTecnicosAsync(
        string? estado, int pagina, int tamano, CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, CalificacionTecnico>> ObtenerCalificacionesAsync(
        IEnumerable<int> tecnicoIds, CancellationToken ct = default);

    /// <summary>Desvincula las cuentas externas (Google) del usuario.</summary>
    Task EliminarProveedoresAsync(int usuarioId, CancellationToken ct = default);
}

public interface ITokenRepository
{
    void AgregarRefreshToken(RefreshToken token);
    Task<RefreshToken?> ObtenerRefreshTokenAsync(string tokenHash, CancellationToken ct = default);
    Task RevocarTodosAsync(int usuarioId, DateTime ahora, CancellationToken ct = default);

    void AgregarCodigo(CodigoVerificacion codigo);
    Task<CodigoVerificacion?> ObtenerUltimoCodigoAsync(int usuarioId, string tipo, CancellationToken ct = default);
    Task InvalidarCodigosAsync(int usuarioId, string tipo, CancellationToken ct = default);
    Task<int> ContarCodigosDesdeAsync(int usuarioId, string tipo, DateTime desde, CancellationToken ct = default);
}

public interface IDispositivoRepository
{
    Task<DispositivoPush?> ObtenerPorTokenAsync(string token, CancellationToken ct = default);
    Task<IReadOnlyList<string>> ObtenerTokensAsync(int usuarioId, CancellationToken ct = default);
    void Agregar(DispositivoPush dispositivo);
    void Eliminar(DispositivoPush dispositivo);
    Task EliminarDeUsuarioAsync(int usuarioId, CancellationToken ct = default);
}

public interface ISolicitudRepository
{
    Task<(IReadOnlyList<Solicitud> Items, int Total)> ListarAsync(
        UsuarioActual usuario, int pagina, int tamano, CancellationToken ct = default);
    Task<IReadOnlyList<Solicitud>> ListarPendientesConUbicacionAsync(CancellationToken ct = default);
    Task<Solicitud?> ObtenerDetalleAsync(int id, CancellationToken ct = default);
    Task<Solicitud?> ObtenerPorOfertaAsync(int ofertaId, CancellationToken ct = default);
    void Agregar(Solicitud solicitud);
    Task<IReadOnlyList<Mensaje>> ListarMensajesAsync(int solicitudId, CancellationToken ct = default);
    void AgregarMensaje(Mensaje mensaje);

    // ---- Usados al eliminar una cuenta ----
    /// <summary>Servicios en curso (Aceptada, EnCamino, EnProceso) donde participa el usuario.</summary>
    Task<int> ContarServiciosActivosAsync(int usuarioId, CancellationToken ct = default);
    Task<IReadOnlyList<Solicitud>> ListarPendientesDelClienteAsync(int clienteId, CancellationToken ct = default);
    Task<IReadOnlyList<Oferta>> ListarOfertasEnPendientesDelTecnicoAsync(int tecnicoId, CancellationToken ct = default);

    // ---------------- Perfil del tecnico ----------------
    Task<IReadOnlyList<ResenaTecnico>> ListarResenasDeTecnicoAsync(int tecnicoId, int maximo, CancellationToken ct = default);
    Task<int> ContarFinalizadasDelTecnicoAsync(int tecnicoId, CancellationToken ct = default);
    Task<decimal> SumarGananciasDelTecnicoAsync(int tecnicoId, CancellationToken ct = default);
    Task<(IReadOnlyList<Oferta> Items, int Total)> ListarOfertasDelTecnicoAsync(
        int tecnicoId, int pagina, int tamano, CancellationToken ct = default);
    void EliminarOferta(Oferta oferta);

    // ---------------- Tareas automaticas (vencimiento y recordatorios) ----------------
    /// <summary>Pendientes, Aceptadas y Finalizadas sin calificar: candidatas a vencer o a recordatorio.</summary>
    Task<IReadOnlyList<Solicitud>> ListarParaTareasAsync(CancellationToken ct = default);
}

public interface ICategoriaRepository
{
    Task<IReadOnlyList<Categoria>> ListarAsync(bool incluirInactivas, CancellationToken ct = default);
    Task<Categoria?> ObtenerPorIdAsync(int id, CancellationToken ct = default);
    Task<bool> ExisteNombreAsync(string nombre, int? excluirId, CancellationToken ct = default);
    Task<bool> ExisteActivaAsync(string nombre, CancellationToken ct = default);
    void Agregar(Categoria categoria);
}

public interface IArchivoRepository
{
    Task<Archivo?> ObtenerPorIdAsync(int id, CancellationToken ct = default);
    void Agregar(Archivo archivo);
    void Eliminar(Archivo archivo);
}

public interface IReporteRepository
{
    Task<ReporteDto> ObtenerResumenAsync(CancellationToken ct = default);
}

// ---------------------------- Servicios externos ----------------------------

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verificar(string password, string hash);
}

public interface ITokenService
{
    TokenAcceso GenerarAccessToken(Usuario usuario);

    /// <summary>Texto aleatorio criptograficamente seguro (para refresh tokens).</summary>
    string GenerarTokenAleatorio();

    /// <summary>Codigo de <paramref name="digitos"/> numeros (verificacion de correo).</summary>
    string GenerarCodigoNumerico(int digitos);

    /// <summary>Clave temporal alfanumerica facil de leer (recuperacion de contrasena).</summary>
    string GenerarClaveTemporal(int longitud);

    /// <summary>SHA-256 en hexadecimal. Se usa para guardar tokens y codigos sin texto plano.</summary>
    string CalcularHash(string valor);
}

public interface IEmailSender
{
    Task EnviarAsync(string para, string asunto, string cuerpoHtml, CancellationToken ct = default);
}

public interface IGoogleTokenValidator
{
    bool EstaConfigurado { get; }

    /// <summary>Valida firma, emisor, audiencia y expiracion del id_token. Devuelve null si no es valido.</summary>
    Task<UsuarioGoogle?> ValidarAsync(string idToken, CancellationToken ct = default);
}

public interface INotificador
{
    /// <summary>Envia una notificacion push a todos los telefonos del usuario. Nunca lanza excepciones.</summary>
    Task NotificarAsync(int usuarioId, string titulo, string mensaje,
        IDictionary<string, string>? datos = null, CancellationToken ct = default);
}

public interface IAlmacenamientoArchivos
{
    Task<string> GuardarAsync(Stream contenido, string extension, string carpeta, CancellationToken ct = default);
    Task<Stream?> AbrirAsync(string rutaRelativa, CancellationToken ct = default);
    Task EliminarAsync(string rutaRelativa, CancellationToken ct = default);
}

/// <summary>Valores de configuracion del modulo de autenticacion (salen de appsettings / variables de entorno).</summary>
public sealed class ConfiguracionAuth
{
    public int AccessTokenMinutos { get; set; } = 30;
    public int RefreshTokenDias { get; set; } = 7;
    public int CodigoMinutos { get; set; } = 15;
    public int CodigosMaximosPorHora { get; set; } = 5;
}
