namespace ServiHogar.Domain;

/// <summary>
/// Estados por los que pasa una solicitud y reglas de quien puede moverla de un estado a otro.
///
///   Pendiente --(cliente acepta oferta)--> Aceptada --(tecnico)--> EnCamino
///   EnCamino --(tecnico)--> EnProceso --(tecnico)--> Finalizada
///   Pendiente / Aceptada / EnCamino --(cliente, con motivo)--> Cancelada
///   Aceptada / EnCamino --(tecnico se retira, con motivo)--> Pendiente
///   Cualquier estado no final --(admin)--> Cancelada
/// </summary>
public static class EstadosSolicitud
{
    public const string Pendiente = "Pendiente";
    public const string Aceptada = "Aceptada";
    public const string EnCamino = "EnCamino";
    public const string EnProceso = "EnProceso";
    public const string Finalizada = "Finalizada";
    public const string Cancelada = "Cancelada";

    public static readonly string[] Todos =
        { Pendiente, Aceptada, EnCamino, EnProceso, Finalizada, Cancelada };

    // El tecnico solo puede avanzar un paso a la vez y en este orden.
    private static readonly Dictionary<string, string> SiguientePasoTecnico = new()
    {
        [Aceptada] = EnCamino,
        [EnCamino] = EnProceso,
        [EnProceso] = Finalizada
    };

    public static bool Existe(string? estado) => estado is not null && Todos.Contains(estado);

    public static bool EsFinal(string estado) => estado is Finalizada or Cancelada;

    /// <summary>Indica si un rol puede cambiar la solicitud de <paramref name="actual"/> a <paramref name="nuevo"/>.</summary>
    public static bool PuedeCambiar(string actual, string nuevo, string rol)
    {
        if (rol == Roles.Tecnico)
        {
            return SiguientePasoTecnico.TryGetValue(actual, out var siguiente) && siguiente == nuevo;
        }

        if (nuevo != Cancelada)
        {
            return false;
        }

        return rol switch
        {
            Roles.Cliente => actual is Pendiente or Aceptada or EnCamino,
            Roles.Admin => !EsFinal(actual),
            _ => false
        };
    }

    // El chat y las evidencias dependen tambien del tiempo (ventana de 48 h): ver Solicitud.PermiteChat/PermiteEvidencias.
}
