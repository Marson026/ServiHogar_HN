namespace ServiHogar.Application;

/// <summary>Resumen estadistico para el panel del administrador.</summary>
public class ReporteService
{
    private readonly IReporteRepository _repository;

    public ReporteService(IReporteRepository repository)
    {
        _repository = repository;
    }

    public Task<ReporteDto> ObtenerResumenAsync(CancellationToken ct = default) =>
        _repository.ObtenerResumenAsync(ct);
}
