using System.ComponentModel.DataAnnotations;

namespace ServiHogar.Application;

// Los atributos [Required], [EmailAddress], etc. hacen que ASP.NET responda 400 automaticamente
// antes de llegar al servicio. El servicio vuelve a validar las reglas importantes
// (por ejemplo el rol) para que tambien queden cubiertas por las pruebas unitarias.

public class RegistroDto
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato valido.")]
    [StringLength(150, ErrorMessage = "El correo es demasiado largo.")]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contrasena es obligatoria.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contrasena debe tener al menos 8 caracteres.")]
    public string Password { get; set; } = string.Empty;

    /// <summary>Solo "Cliente" o "Tecnico". El rol Admin no se puede auto-asignar.</summary>
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    public string Rol { get; set; } = "Cliente";
}

public class VerificarCorreoDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato valido.")]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "El codigo es obligatorio.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "El codigo debe tener 6 digitos.")]
    public string Codigo { get; set; } = string.Empty;
}

public class CorreoDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato valido.")]
    public string Correo { get; set; } = string.Empty;
}

public class LoginDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato valido.")]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contrasena es obligatoria.")]
    public string Password { get; set; } = string.Empty;
}

public class RefreshDto
{
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    public string RefreshToken { get; set; } = string.Empty;
}

public class LogoutDto
{
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>Token FCM del telefono, para dejar de enviarle notificaciones.</summary>
    public string? TokenDispositivo { get; set; }
}

public class RestablecerPasswordDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato valido.")]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La clave temporal es obligatoria.")]
    public string ClaveTemporal { get; set; } = string.Empty;

    [Required(ErrorMessage = "Este dato es obligatorio.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contrasena debe tener al menos 8 caracteres.")]
    public string NuevaPassword { get; set; } = string.Empty;
}

public class GoogleLoginDto
{
    /// <summary>id_token que la app obtiene con Credential Manager / Google Sign-In.</summary>
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    public string IdToken { get; set; } = string.Empty;

    /// <summary>Rol para cuentas nuevas: "Cliente" (por defecto) o "Tecnico".</summary>
    public string? Rol { get; set; }
}

public class RegistrarDispositivoDto
{
    [Required(ErrorMessage = "El token es obligatorio.")]
    [StringLength(4096)]
    public string Token { get; set; } = string.Empty;
}

public class UsuarioDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public string EstadoVerificacion { get; set; } = string.Empty;
    public string? MotivoRechazo { get; set; }
    public bool CorreoVerificado { get; set; }

    /// <summary>False en cuentas creadas solo con Google (no se pide contrasena para eliminarlas).</summary>
    public bool TienePassword { get; set; }

    /// <summary>Para tecnicos: true cuando ya subio DNI y constancia de oficio.</summary>
    public bool DocumentosCompletos { get; set; }

    // ---------------- Perfil ----------------
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public string? Especialidad { get; set; }
    public string? SobreMi { get; set; }
    public string? Avatar { get; set; }
    public bool Disponible { get; set; }
    public int? FotoPerfilId { get; set; }

    /// <summary>True si la cuenta esta vinculada con Google.</summary>
    public bool VinculadoGoogle { get; set; }
    public DateTime FechaRegistro { get; set; }
}

/// <summary>
/// Datos que el usuario puede editar de su perfil. El correo y el rol NO se cambian aqui.
/// Los campos opcionales vacios se guardan como "sin dato".
/// </summary>
public class ActualizarPerfilDto
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(200, ErrorMessage = "El nombre es demasiado largo.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(60, ErrorMessage = "El telefono es demasiado largo.")]
    public string? Telefono { get; set; }

    [StringLength(400, ErrorMessage = "La direccion es demasiado larga.")]
    public string? Direccion { get; set; }

    /// <summary>Solo tecnicos. Oficios separados por coma.</summary>
    [StringLength(300, ErrorMessage = "La especialidad es demasiado larga.")]
    public string? Especialidad { get; set; }

    /// <summary>Solo tecnicos.</summary>
    [StringLength(600, ErrorMessage = "El texto \"Sobre mi\" es demasiado largo.")]
    public string? SobreMi { get; set; }

    /// <summary>a1..a8, o null para no usar avatar.</summary>
    public string? Avatar { get; set; }

    /// <summary>Solo tecnicos. Si se omite, no cambia.</summary>
    public bool? Disponible { get; set; }
}

public class CambiarPasswordDto
{
    /// <summary>Obligatoria si la cuenta ya tiene contrasena (las cuentas solo-Google pueden crear una).</summary>
    public string? PasswordActual { get; set; }

    [Required(ErrorMessage = "Escribe la nueva contrasena.")]
    [StringLength(200, ErrorMessage = "La contrasena es demasiado larga.")]
    public string PasswordNueva { get; set; } = string.Empty;
}

/// <summary>Perfil publico de un tecnico: lo ve cualquier usuario con sesion (no incluye correo ni telefono).</summary>
public class PerfilTecnicoDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int? FotoPerfilId { get; set; }
    public string? Avatar { get; set; }
    public string? Especialidad { get; set; }
    public string? SobreMi { get; set; }
    public bool Verificado { get; set; }
    public double? Calificacion { get; set; }
    public int TotalResenas { get; set; }
    public int TrabajosFinalizados { get; set; }
    public DateTime MiembroDesde { get; set; }
    public List<ResenaPublicaDto> Resenas { get; set; } = new();
}

public class ResenaPublicaDto
{
    public int Calificacion { get; set; }
    public string Comentario { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public string NombreCliente { get; set; } = string.Empty;
}

/// <summary>Resumen que ve el tecnico en su perfil.</summary>
public class ResumenTecnicoDto
{
    public int TrabajosFinalizados { get; set; }
    public int ServiciosActivos { get; set; }
    public int OfertasPendientes { get; set; }
    public double? Calificacion { get; set; }
    public int TotalResenas { get; set; }

    /// <summary>Suma de los precios de sus ofertas aceptadas en servicios finalizados (no es un pago real).</summary>
    public decimal GananciasEstimadas { get; set; }
}

/// <summary>Oferta que el tecnico envio, con el resultado para el.</summary>
public class OfertaEnviadaDto
{
    public int OfertaId { get; set; }
    public int SolicitudId { get; set; }
    public string Categoria { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string NombreCliente { get; set; } = string.Empty;
    public decimal Precio { get; set; }
    public string TiempoEstimado { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public string EstadoSolicitud { get; set; } = string.Empty;

    /// <summary>Pendiente (el cliente aun no elige), Aceptada o NoSeleccionada.</summary>
    public string Resultado { get; set; } = string.Empty;
}

public class AuthResponseDto
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTime AccessTokenExpiracion { get; set; }
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime RefreshTokenExpiracion { get; set; }
    public UsuarioDto Usuario { get; set; } = new();
}

public class MensajeRespuestaDto
{
    public MensajeRespuestaDto() { }
    public MensajeRespuestaDto(string mensaje) => Mensaje = mensaje;

    public string Mensaje { get; set; } = string.Empty;
}

public class TecnicoAdminDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string EstadoVerificacion { get; set; } = string.Empty;
    public string? MotivoRechazo { get; set; }
    public DateTime FechaRegistro { get; set; }
    public int? DocumentoDniId { get; set; }
    public int? ConstanciaOficioId { get; set; }
    public double? CalificacionPromedio { get; set; }
    public int TotalResenas { get; set; }
}

public class VerificarTecnicoDto
{
    /// <summary>"Aprobado" o "Rechazado".</summary>
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    public string Estado { get; set; } = string.Empty;

    /// <summary>Obligatorio cuando se rechaza; se le muestra al tecnico.</summary>
    [StringLength(300, ErrorMessage = "El motivo debe tener como maximo 300 caracteres.")]
    public string? Motivo { get; set; }
}

/// <summary>Respuesta paginada estandar para todos los listados.</summary>
public class PaginaDto<T>
{
    public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();
    public int Pagina { get; set; }
    public int Tamano { get; set; }
    public int Total { get; set; }
    public int TotalPaginas => Tamano == 0 ? 0 : (int)Math.Ceiling(Total / (double)Tamano);

    public const int TamanoMaximo = 100;

    /// <summary>Corrige valores fuera de rango (pagina &lt; 1, tamano &gt; 100...).</summary>
    public static (int Pagina, int Tamano) Normalizar(int pagina, int tamano) =>
        (Math.Max(1, pagina), Math.Clamp(tamano, 1, TamanoMaximo));
}
