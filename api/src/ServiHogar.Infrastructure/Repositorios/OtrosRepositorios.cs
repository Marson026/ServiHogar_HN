using ServiHogar.Application;
using ServiHogar.Domain;
using Microsoft.EntityFrameworkCore;

namespace ServiHogar.Infrastructure.Repositorios;

public class DispositivoRepository : IDispositivoRepository
{
    private readonly ServiHogarDbContext _context;

    public DispositivoRepository(ServiHogarDbContext context) => _context = context;

    public Task<DispositivoPush?> ObtenerPorTokenAsync(string token, CancellationToken ct = default) =>
        _context.DispositivosPush.SingleOrDefaultAsync(d => d.Token == token, ct);

    public async Task<IReadOnlyList<string>> ObtenerTokensAsync(int usuarioId, CancellationToken ct = default) =>
        await _context.DispositivosPush.Where(d => d.UsuarioId == usuarioId).Select(d => d.Token).ToListAsync(ct);

    public void Agregar(DispositivoPush dispositivo) => _context.DispositivosPush.Add(dispositivo);

    public void Eliminar(DispositivoPush dispositivo) => _context.DispositivosPush.Remove(dispositivo);

    public async Task EliminarDeUsuarioAsync(int usuarioId, CancellationToken ct = default) =>
        _context.DispositivosPush.RemoveRange(await _context.DispositivosPush.Where(d => d.UsuarioId == usuarioId).ToListAsync(ct));
}

public class CategoriaRepository : ICategoriaRepository
{
    private readonly ServiHogarDbContext _context;

    public CategoriaRepository(ServiHogarDbContext context) => _context = context;

    public async Task<IReadOnlyList<Categoria>> ListarAsync(bool incluirInactivas, CancellationToken ct = default)
    {
        var query = _context.Categorias.AsNoTracking();
        if (!incluirInactivas) query = query.Where(c => c.Activa);
        return await query.OrderBy(c => c.Nombre).ToListAsync(ct);
    }

    public Task<Categoria?> ObtenerPorIdAsync(int id, CancellationToken ct = default) =>
        _context.Categorias.SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> ExisteNombreAsync(string nombre, int? excluirId, CancellationToken ct = default) =>
        _context.Categorias.AnyAsync(c => c.Nombre.ToLower() == nombre.ToLower() && c.Id != excluirId, ct);

    public Task<bool> ExisteActivaAsync(string nombre, CancellationToken ct = default) =>
        _context.Categorias.AnyAsync(c => c.Activa && c.Nombre == nombre, ct);

    public void Agregar(Categoria categoria) => _context.Categorias.Add(categoria);
}

public class ArchivoRepository : IArchivoRepository
{
    private readonly ServiHogarDbContext _context;

    public ArchivoRepository(ServiHogarDbContext context) => _context = context;

    public Task<Archivo?> ObtenerPorIdAsync(int id, CancellationToken ct = default) =>
        _context.Archivos.Include(a => a.Solicitud).AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct);

    public void Agregar(Archivo archivo) => _context.Archivos.Add(archivo);

    public void Eliminar(Archivo archivo) => _context.Archivos.Remove(archivo);
}

public class ReporteRepository : IReporteRepository
{
    private readonly ServiHogarDbContext _context;

    public ReporteRepository(ServiHogarDbContext context) => _context = context;

    public async Task<ReporteDto> ObtenerResumenAsync(CancellationToken ct = default)
    {
        // Conteos agrupados en SQL (una consulta por grupo, no una por solicitud).
        var porEstado = await _context.Solicitudes
            .GroupBy(s => s.Estado)
            .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.Estado, x => x.Cantidad, ct);

        var porRol = await _context.Usuarios
            .GroupBy(u => u.Rol)
            .Select(g => new { Rol = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.Rol, x => x.Cantidad, ct);

        var porCategoria = await _context.Solicitudes
            .GroupBy(s => s.Categoria)
            .Select(g => new ConteoCategoriaDto { Categoria = g.Key, Cantidad = g.Count() })
            .OrderByDescending(x => x.Cantidad)
            .ToListAsync(ct);

        // El precio se guarda como TEXT en SQLite, por eso la suma se hace en memoria.
        var preciosFinalizados = await _context.Ofertas
            .Where(o => o.Aceptada && o.Solicitud.Estado == EstadosSolicitud.Finalizada)
            .Select(o => o.Precio)
            .ToListAsync(ct);

        var tecnicosPendientes = await _context.Usuarios
            .CountAsync(u => u.Rol == Roles.Tecnico && u.EstadoVerificacion == EstadosVerificacion.Pendiente, ct);

        double? promedio = await _context.Resenas.AnyAsync(ct)
            ? await _context.Resenas.AverageAsync(r => (double)r.Calificacion, ct)
            : null;

        int Estado(string e) => porEstado.GetValueOrDefault(e);

        return new ReporteDto
        {
            TotalSolicitudes = porEstado.Values.Sum(),
            SolicitudesPendientes = Estado(EstadosSolicitud.Pendiente),
            SolicitudesEnProceso = Estado(EstadosSolicitud.Aceptada) + Estado(EstadosSolicitud.EnCamino) + Estado(EstadosSolicitud.EnProceso),
            SolicitudesFinalizadas = Estado(EstadosSolicitud.Finalizada),
            SolicitudesCanceladas = Estado(EstadosSolicitud.Cancelada),
            TotalClientes = porRol.GetValueOrDefault(Roles.Cliente),
            TotalTecnicos = porRol.GetValueOrDefault(Roles.Tecnico),
            TecnicosPendientes = tecnicosPendientes,
            IngresosTotales = preciosFinalizados.Sum(),
            CalificacionPromedio = promedio is null ? null : Math.Round(promedio.Value, 2),
            SolicitudesPorCategoria = porCategoria
        };
    }
}
