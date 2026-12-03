namespace ServiHogar.Domain;

/// <summary>
/// Roles del sistema. Se manejan como constantes (y no como tabla) porque son fijos:
/// asi se evitan errores de escritura ("tecnico" vs "Tecnico") en todo el codigo.
/// </summary>
public static class Roles
{
    public const string Cliente = "Cliente";
    public const string Tecnico = "Tecnico";
    public const string Admin = "Admin";

    /// <summary>Roles que una persona puede elegir al registrarse por su cuenta.</summary>
    public static readonly string[] Registrables = { Cliente, Tecnico };

    public static bool EsRegistrable(string? rol) => Registrables.Contains(rol);
}

/// <summary>Estados de verificacion de la cuenta de un tecnico.</summary>
public static class EstadosVerificacion
{
    public const string Pendiente = "Pendiente";
    public const string Aprobado = "Aprobado";
    public const string Rechazado = "Rechazado";

    public static bool EsDecisionValida(string? estado) => estado is Aprobado or Rechazado;
}
