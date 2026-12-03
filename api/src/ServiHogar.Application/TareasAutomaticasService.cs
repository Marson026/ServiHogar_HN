using ServiHogar.Domain;

namespace ServiHogar.Application;

/// <summary>
/// Tareas que se ejecutan solas cada cierto tiempo (las lanza un BackgroundService en la API):
///  - Vence las solicitudes Pendientes con 7 dias o mas (el cliente puede republicarlas).
///  - Recuerda al cliente elegir tecnico (ofertas sin elegir desde hace 24 h).
///  - Recuerda al cliente calificar (24 h despues de finalizar).
///  - Recuerda al tecnico ponerse "En camino" (3 h despues de que lo eligieron).
/// Cada recordatorio se envia una sola vez (se guarda la fecha en la solicitud).
/// </summary>
public class TareasAutomaticasService
{
    private readonly ISolicitudRepository _solicitudes;
    private readonly IUnidadDeTrabajo _unidad;
    private readonly INotificador _notificador;
    private readonly TimeProvider _reloj;

    public TareasAutomaticasService(ISolicitudRepository solicitudes, IUnidadDeTrabajo unidad,
        INotificador notificador, TimeProvider reloj)
    {
        _solicitudes = solicitudes;
        _unidad = unidad;
        _notificador = notificador;
        _reloj = reloj;
    }

    public record Resumen(int Vencidas, int RecordatoriosOfertas, int RecordatoriosCalificar, int RecordatoriosEnCamino);

    public async Task<Resumen> EjecutarAsync(CancellationToken ct = default)
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var avisos = new List<(int UsuarioId, string Titulo, string Texto, int SolicitudId)>();
        int vencidas = 0, ofertas = 0, calificar = 0, enCamino = 0;

        foreach (var s in await _solicitudes.ListarParaTareasAsync(ct))
        {
            if (s.DebeVencer(ahora))
            {
                s.Vencer(ahora);
                vencidas++;
                avisos.Add((s.ClienteId, "Tu solicitud vencio",
                    $"Pasaron {ServicioReglas.DiasVencimiento} dias sin elegir tecnico para \"{s.Categoria}\". Puedes republicarla con un toque.", s.Id));
                foreach (var o in s.Ofertas)
                    avisos.Add((o.TecnicoId, "Solicitud vencida", $"La solicitud de \"{s.Categoria}\" vencio sin que el cliente eligiera.", s.Id));
            }
            else if (s.Estado == EstadosSolicitud.Pendiente && s.RecordatorioOfertas is null &&
                     s.Ofertas.Count > 0 && s.Ofertas.Min(o => o.FechaCreacion).AddHours(ServicioReglas.HorasRecordatorioOfertas) <= ahora)
            {
                s.RecordatorioOfertas = ahora;
                ofertas++;
                avisos.Add((s.ClienteId, "Tienes ofertas esperando",
                    $"{s.Ofertas.Count} tecnico(s) ofertaron para \"{s.Categoria}\". Elige uno para continuar.", s.Id));
            }
            else if (s.Estado == EstadosSolicitud.Finalizada && s.Resena is null && s.RecordatorioCalificar is null &&
                     s.FechaFinalizacion is DateTime fin && fin.AddHours(ServicioReglas.HorasRecordatorioCalificar) <= ahora)
            {
                s.RecordatorioCalificar = ahora;
                calificar++;
                avisos.Add((s.ClienteId, "¿Como te fue?", $"Califica el servicio de \"{s.Categoria}\": ayuda a otros clientes.", s.Id));
            }
            else if (s.Estado == EstadosSolicitud.Aceptada && s.RecordatorioEnCamino is null && s.TecnicoId is int tecnicoId &&
                     (s.FechaActualizacion ?? s.FechaCreacion).AddHours(ServicioReglas.HorasRecordatorioEnCamino) <= ahora)
            {
                s.RecordatorioEnCamino = ahora;
                enCamino++;
                avisos.Add((tecnicoId, "Servicio por atender",
                    $"El cliente te eligio para \"{s.Categoria}\". Marca \"En camino\" cuando salgas o retirate si no podras asistir.", s.Id));
            }
        }

        if (avisos.Count == 0) return new Resumen(0, 0, 0, 0);
        await _unidad.GuardarCambiosAsync(ct);

        // Las notificaciones salen despues de guardar: si algo falla al guardar, no se avisa de mas.
        foreach (var a in avisos)
            await _notificador.NotificarAsync(a.UsuarioId, a.Titulo, a.Texto,
                new Dictionary<string, string> { ["solicitudId"] = a.SolicitudId.ToString() }, ct);

        return new Resumen(vencidas, ofertas, calificar, enCamino);
    }
}
