namespace ServiHogar.Domain;

public class Mensaje
{
    public int Id { get; set; }
    public int SolicitudId { get; set; }
    public Solicitud Solicitud { get; set; } = null!;
    public int EmisorId { get; set; }
    public Usuario Emisor { get; set; } = null!;
    public string Texto { get; set; } = string.Empty;
    public DateTime FechaEnvio { get; set; }
}