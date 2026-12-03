namespace ServiHogar.Domain;

/// <summary>
/// Vincula un usuario con una cuenta de un proveedor externo de identidad (por ejemplo Google).
/// <see cref="IdExterno"/> es el "sub" del id_token de Google, que nunca cambia aunque cambie el correo.
/// </summary>
public class ProveedorExterno
{
    public int Id { get; set; }
    public string Proveedor { get; set; } = string.Empty;
    public string IdExterno { get; set; } = string.Empty;
    public DateTime FechaVinculacion { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    public const string Google = "Google";
}

/// <summary>
/// Refresh token guardado en la base de datos. Solo se guarda su hash (SHA-256),
/// asi que si alguien roba la base de datos no puede usar los tokens.
/// </summary>
public class RefreshToken
{
    public int Id { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public DateTime FechaExpiracion { get; set; }
    public DateTime? FechaRevocacion { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    public bool EstaActivo(DateTime ahora) => FechaRevocacion is null && ahora < FechaExpiracion;

    public void Revocar(DateTime ahora) => FechaRevocacion ??= ahora;
}

/// <summary>
/// Codigo de un solo uso enviado por correo: verificar el correo o recuperar la contrasena.
/// Tambien se guarda solo su hash.
/// </summary>
public class CodigoVerificacion
{
    public const int IntentosMaximos = 5;

    public int Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string CodigoHash { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public DateTime FechaExpiracion { get; set; }
    public bool Usado { get; set; }
    public int Intentos { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    public bool EstaVigente(DateTime ahora) =>
        !Usado && Intentos < IntentosMaximos && ahora < FechaExpiracion;
}

public static class TiposCodigo
{
    public const string VerificarCorreo = "VerificarCorreo";
    public const string RecuperarPassword = "RecuperarPassword";
}

/// <summary>Token de Firebase Cloud Messaging de un telefono, usado para enviar notificaciones push.</summary>
public class DispositivoPush
{
    public int Id { get; set; }
    public string Token { get; set; } = string.Empty;
    public DateTime FechaRegistro { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
}
