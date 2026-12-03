namespace ServiHogar.Domain;

/// <summary>Reglas de los datos de perfil (las comparten la API y las pruebas).</summary>
public static class PerfilReglas
{
    public const int NombreMaximo = 100;
    public const int TelefonoMaximo = 20;
    public const int DireccionMaxima = 200;
    public const int EspecialidadMaxima = 150;
    public const int SobreMiMaximo = 300;

    /// <summary>Avatares ilustrados incluidos en la app.</summary>
    public static readonly IReadOnlyList<string> Avatares = new[] { "a1", "a2", "a3", "a4", "a5", "a6", "a7", "a8" };

    public static bool AvatarValido(string? avatar) => avatar is null || Avatares.Contains(avatar);

    /// <summary>Acepta digitos, espacios, guiones, parentesis y un "+" inicial (ej. "+504 9876-5432").</summary>
    public static bool TelefonoValido(string? telefono)
    {
        if (string.IsNullOrWhiteSpace(telefono)) return true;
        var t = telefono.Trim();
        if (t.Length > TelefonoMaximo) return false;
        var digitos = t.Count(char.IsDigit);
        if (digitos < 8) return false;
        for (var i = 0; i < t.Length; i++)
        {
            var c = t[i];
            if (char.IsDigit(c) || c is ' ' or '-' or '(' or ')') continue;
            if (c == '+' && i == 0) continue;
            return false;
        }
        return true;
    }

    /// <summary>Texto opcional: null si viene vacio; si no, recortado.</summary>
    public static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
