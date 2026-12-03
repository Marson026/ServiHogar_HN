using ServiHogar.Application;
using ServiHogar.Domain;
using Microsoft.EntityFrameworkCore;

namespace ServiHogar.Infrastructure.Repositorios;

public class UsuarioRepository : IUsuarioRepository
{
    private readonly ServiHogarDbContext _context;

    public UsuarioRepository(ServiHogarDbContext context)
    {
        _context = context;
    }

    // Solo se cargan los documentos del tecnico (no todas las fotos que el usuario haya subido).
    private IQueryable<Usuario> ConDocumentos() =>
        _context.Usuarios
            .Include(u => u.Documentos.Where(d =>
                d.Tipo == TiposArchivo.DocumentoDni || d.Tipo == TiposArchivo.ConstanciaOficio))
            .Include(u => u.ProveedoresExternos);

    public Task<bool> ExisteCorreoAsync(string correo, CancellationToken ct = default) =>
        _context.Usuarios.AnyAsync(u => u.Correo == correo, ct);

    public async Task<IReadOnlyList<int>> ListarIdsAdminsAsync(CancellationToken ct = default) =>
        await _context.Usuarios.Where(u => u.Rol == Roles.Admin).Select(u => u.Id).ToListAsync(ct);

    public Task<Usuario?> ObtenerPorIdAsync(int id, CancellationToken ct = default) =>
        ConDocumentos().SingleOrDefaultAsync(u => u.Id == id, ct);

    public Task<Usuario?> ObtenerPorCorreoAsync(string correo, CancellationToken ct = default) =>
        ConDocumentos().SingleOrDefaultAsync(u => u.Correo == correo, ct);

    public Task<Usuario?> ObtenerPorProveedorAsync(string proveedor, string idExterno, CancellationToken ct = default) =>
        ConDocumentos().SingleOrDefaultAsync(u =>
            u.ProveedoresExternos.Any(p => p.Proveedor == proveedor && p.IdExterno == idExterno), ct);

    public void Agregar(Usuario usuario) => _context.Usuarios.Add(usuario);

    public async Task<(IReadOnlyList<Usuario> Items, int Total)> ListarTecnicosAsync(
        string? estado, int pagina, int tamano, CancellationToken ct = default)
    {
        var query = ConDocumentos().AsNoTracking().Where(u => u.Rol == Roles.Tecnico);
        if (estado is not null)
            query = query.Where(u => u.EstadoVerificacion == estado);

        var total = await query.CountAsync(ct);
        var items = await query
            // Primero los pendientes (los que el admin tiene que revisar).
            .OrderBy(u => u.EstadoVerificacion == EstadosVerificacion.Pendiente ? 0 : 1)
            .ThenByDescending(u => u.FechaRegistro)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyDictionary<int, CalificacionTecnico>> ObtenerCalificacionesAsync(
        IEnumerable<int> tecnicoIds, CancellationToken ct = default)
    {
        var ids = tecnicoIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<int, CalificacionTecnico>();

        var datos = await _context.Resenas
            .Where(r => ids.Contains(r.TecnicoId))
            .GroupBy(r => r.TecnicoId)
            .Select(g => new { TecnicoId = g.Key, Promedio = g.Average(r => (double)r.Calificacion), Total = g.Count() })
            .ToListAsync(ct);

        return datos.ToDictionary(d => d.TecnicoId, d => new CalificacionTecnico(d.Promedio, d.Total));
    }

    public async Task EliminarProveedoresAsync(int usuarioId, CancellationToken ct = default)
    {
        var vinculos = await _context.ProveedoresExternos.Where(p => p.UsuarioId == usuarioId).ToListAsync(ct);
        _context.ProveedoresExternos.RemoveRange(vinculos);
    }
}
