namespace ServiHogar.Domain;

public class Categoria
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Precio de la visita de diagnostico en Lempiras.</summary>
    public decimal PrecioBase { get; set; }

    /// <summary>Las categorias no se borran fisicamente (hay solicitudes que las usan); se desactivan.</summary>
    public bool Activa { get; set; } = true;
}
