using System.Text.RegularExpressions;

namespace ServiHogar.Domain;

/// <summary>
/// Validaciones de datos de entrada del negocio. Devuelven un diccionario campo -> errores
/// para que la API responda 400 con el detalle de cada campo.
/// </summary>
public static partial class SolicitudReglas
{
    public const int CategoriaMaxima = 50;
    public const int DescripcionMaxima = 500;
    public const int MensajeMaximo = 1000;
    public const int ComentarioMaximo = 500;
    public const int FotosMaximas = 5;
    public const long ArchivoMaximoBytes = 5 * 1024 * 1024;
    public const decimal PrecioMinimo = 1m;
    public const decimal PrecioMaximo = 100_000m;

    public static readonly string[] TiposImagenPermitidos = { "image/jpeg", "image/png", "image/webp" };

    public static IReadOnlyDictionary<string, string[]> ValidarSolicitud(
        string? categoria, string? descripcion, double? latitud, double? longitud, int cantidadFotos)
    {
        var errores = new Dictionary<string, string[]>();
        ValidarTexto(categoria, "Categoria", "La categoria", CategoriaMaxima, errores);
        ValidarTexto(descripcion, "Descripcion", "La descripcion", DescripcionMaxima, errores);

        if (latitud is not null || longitud is not null)
        {
            if (!Geo.CoordenadasValidas(latitud, longitud))
                errores["Ubicacion"] = new[] { "Latitud debe estar entre -90 y 90 y longitud entre -180 y 180." };
        }

        if (cantidadFotos > FotosMaximas)
            errores["Fotos"] = new[] { $"Se permiten como maximo {FotosMaximas} fotos." };

        return errores;
    }

    public static IReadOnlyDictionary<string, string[]> ValidarOferta(decimal precio, string? tiempoEstimado)
    {
        var errores = new Dictionary<string, string[]>();

        if (precio < PrecioMinimo || precio > PrecioMaximo)
            errores["Precio"] = new[] { $"El precio debe estar entre {PrecioMinimo} y {PrecioMaximo} Lempiras." };

        if (string.IsNullOrWhiteSpace(tiempoEstimado) || !FormatoTiempo().IsMatch(tiempoEstimado.Trim()))
            errores["TiempoEstimado"] = new[] { "El tiempo estimado debe tener el formato hh:mm (por ejemplo 02:30)." };

        return errores;
    }

    public static IReadOnlyDictionary<string, string[]> ValidarArchivo(
        string campo, string? contentType, long tamanoBytes)
    {
        var errores = new Dictionary<string, string[]>();

        if (tamanoBytes <= 0)
            errores[campo] = new[] { "El archivo esta vacio." };
        else if (tamanoBytes > ArchivoMaximoBytes)
            errores[campo] = new[] { "Cada archivo puede pesar como maximo 5 MB." };
        else if (contentType is null || !TiposImagenPermitidos.Contains(contentType.ToLowerInvariant()))
            errores[campo] = new[] { "Solo se permiten imagenes JPG, PNG o WEBP." };

        return errores;
    }

    public static void ValidarTexto(
        string? valor, string campo, string etiqueta, int maximo,
        IDictionary<string, string[]> errores)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            errores[campo] = new[] { $"{etiqueta} es un dato obligatorio." };
            return;
        }

        // Se cuentan "runes" y no chars para que los emojis o tildes cuenten como un caracter.
        var cantidad = valor.Trim().EnumerateRunes().Count();
        if (cantidad > maximo)
        {
            errores[campo] = new[] { $"{etiqueta} debe tener como maximo {maximo} caracteres." };
        }
    }

    [GeneratedRegex(@"^([01]?\d|2[0-3]):[0-5]\d$")]
    private static partial Regex FormatoTiempo();
}
