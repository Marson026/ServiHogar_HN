using ServiHogar.Application;

namespace ServiHogar.Api;

/// <summary>
/// Ejecuta TareasAutomaticasService cada 15 minutos (vencimiento de solicitudes y recordatorios).
/// Nota IIS: para que corra aunque nadie use la API, el grupo de aplicaciones debe tener
/// "Modo de inicio = AlwaysRunning" y "Tiempo de espera de inactividad = 0".
/// </summary>
public sealed class TareasEnSegundoPlano : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(15);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<TareasEnSegundoPlano> _log;

    public TareasEnSegundoPlano(IServiceScopeFactory scopes, ILogger<TareasEnSegundoPlano> log)
    {
        _scopes = scopes;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Espera inicial corta para no competir con el arranque (migraciones, datos iniciales).
        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); } catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(Intervalo);
        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var r = await scope.ServiceProvider.GetRequiredService<TareasAutomaticasService>().EjecutarAsync(stoppingToken);
                if (r.Vencidas + r.RecordatoriosOfertas + r.RecordatoriosCalificar + r.RecordatoriosEnCamino > 0)
                    _log.LogInformation("Tareas: {Vencidas} vencidas, {Ofertas} rec. ofertas, {Calificar} rec. calificar, {EnCamino} rec. en camino",
                        r.Vencidas, r.RecordatoriosOfertas, r.RecordatoriosCalificar, r.RecordatoriosEnCamino);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                _log.LogError(ex, "Fallo la ejecucion de las tareas automaticas");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
