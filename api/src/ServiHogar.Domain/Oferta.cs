namespace ServiHogar.Domain;

public class Oferta
{
    public int Id { get; set; }
    public decimal Precio { get; set; }
    public string TiempoEstimado { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public bool Aceptada { get; set; } = false;

    public int SolicitudId { get; set; }
    public Solicitud Solicitud { get; set; } = null!;

    public int TecnicoId { get; set; }
    public Usuario Tecnico { get; set; } = null!;
}