namespace ServiHogar.Domain;

public class Resena
{
    public int Id { get; set; }
    public int Calificacion { get; set; }
    public string Comentario { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }

    public int SolicitudId { get; set; }
    public Solicitud Solicitud { get; set; } = null!;

    /// <summary>Tecnico calificado. Se guarda directo para calcular su promedio sin recorrer solicitudes.</summary>
    public int TecnicoId { get; set; }
}
