namespace ServiHogar.Domain;

/// <summary>
/// Se lanza cuando una operacion viola una regla del negocio por el estado actual de los datos
/// (por ejemplo: ofertar en una solicitud ya aceptada o calificar dos veces).
/// La API la traduce a HTTP 409 Conflict.
/// </summary>
public class ReglaNegocioException : Exception
{
    public ReglaNegocioException(string mensaje) : base(mensaje)
    {
    }
}
