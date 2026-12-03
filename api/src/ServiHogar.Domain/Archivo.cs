namespace ServiHogar.Domain;

/// <summary>
/// Archivo subido a la plataforma (fotos del problema, evidencias y documentos del tecnico).
/// El archivo fisico se guarda en disco; en la base de datos solo queda su ruta y sus datos.
/// </summary>
public class Archivo
{
    public int Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string NombreOriginal { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long TamanoBytes { get; set; }
    public string RutaRelativa { get; set; } = string.Empty;
    public DateTime FechaSubida { get; set; }

    /// <summary>Usuario que subio el archivo.</summary>
    public int PropietarioId { get; set; }
    public Usuario Propietario { get; set; } = null!;

    /// <summary>Solicitud a la que pertenece (fotos y evidencias). Null para documentos del tecnico.</summary>
    public int? SolicitudId { get; set; }
    public Solicitud? Solicitud { get; set; }
}

public static class TiposArchivo
{
    public const string FotoProblema = "FotoProblema";
    public const string Evidencia = "Evidencia";
    public const string DocumentoDni = "DocumentoDni";
    public const string ConstanciaOficio = "ConstanciaOficio";
    public const string FotoPerfil = "FotoPerfil";

    public static bool EsDocumentoTecnico(string tipo) => tipo is DocumentoDni or ConstanciaOficio;
}
