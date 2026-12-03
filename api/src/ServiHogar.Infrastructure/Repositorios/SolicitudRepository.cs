using ServiHogar.Application;
using ServiHogar.Domain;
using Microsoft.EntityFrameworkCore;

namespace ServiHogar.Infrastructure.Repositorios;

public class SolicitudRepository : ISolicitudRepository
{
    private readonly ServiHogarDbContext _context;

    public SolicitudRepository(ServiHogarDbContext context)
    {
        _context = context;
    }

    public async Task<(IReadOnlyList<Solicitud> Items, int Total)> ListarAsync(
        UsuarioActual usuario, int pagina, int tamano, CancellationToken ct = default)
    {
        var query = _context.Solicitudes.AsNoTracking();

        if (usuario.EsCliente)
        {
            query = query.Where(s => s.ClienteId == usuario.Id);
        }
        else if (usuario.EsTecnico)
        {
            // Servicios asignados + solicitudes donde el tecnico envio una oferta.
            // Las pendientes nuevas se buscan por cercania en /api/solicitudes/cercanas.
            query = query.Where(s => s.TecnicoId == usuario.Id || s.Ofertas.Any(o => o.TecnicoId == usuario.Id));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .Include(s => s.Cliente)
            .Include(s => s.Tecnico)
            .Include(s => s.Resena)
            .Include(s => s.Ofertas)
            .OrderByDescending(s => s.FechaCreacion)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .AsSplitQuery()
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<Solicitud>> ListarPendientesConUbicacionAsync(CancellationToken ct = default) =>
        await _context.Solicitudes
            .AsNoTracking()
            .Include(s => s.Cliente)
            .Include(s => s.Ofertas)
            .Where(s => s.Estado == EstadosSolicitud.Pendiente && s.Latitud != null && s.Longitud != null)
            .ToListAsync(ct);

    public Task<Solicitud?> ObtenerDetalleAsync(int id, CancellationToken ct = default) =>
        ConTodo().SingleOrDefaultAsync(s => s.Id == id, ct);

    public Task<Solicitud?> ObtenerPorOfertaAsync(int ofertaId, CancellationToken ct = default) =>
        ConTodo().SingleOrDefaultAsync(s => s.Ofertas.Any(o => o.Id == ofertaId), ct);

    public void Agregar(Solicitud solicitud) => _context.Solicitudes.Add(solicitud);

    public async Task<IReadOnlyList<Solicitud>> ListarParaTareasAsync(CancellationToken ct = default) =>
        await _context.Solicitudes
            .Include(s => s.Ofertas)
            .Include(s => s.Resena)
            .Where(s => s.Estado == EstadosSolicitud.Pendiente ||
                        (s.Estado == EstadosSolicitud.Aceptada && s.RecordatorioEnCamino == null) ||
                        (s.Estado == EstadosSolicitud.Finalizada && s.Resena == null && s.RecordatorioCalificar == null))
            .AsSplitQuery()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Mensaje>> ListarMensajesAsync(int solicitudId, CancellationToken ct = default) =>
        await _context.Mensajes
            .Include(m => m.Emisor)
            .Where(m => m.SolicitudId == solicitudId)
            .OrderBy(m => m.FechaEnvio)
            .AsNoTracking()
            .ToListAsync(ct);

    public void AgregarMensaje(Mensaje mensaje) => _context.Mensajes.Add(mensaje);

    public Task<int> ContarServiciosActivosAsync(int usuarioId, CancellationToken ct = default) =>
        _context.Solicitudes.CountAsync(s =>
            (s.ClienteId == usuarioId || s.TecnicoId == usuarioId) &&
            (s.Estado == EstadosSolicitud.Aceptada || s.Estado == EstadosSolicitud.EnCamino || s.Estado == EstadosSolicitud.EnProceso), ct);

    public async Task<IReadOnlyList<Solicitud>> ListarPendientesDelClienteAsync(int clienteId, CancellationToken ct = default) =>
        await _context.Solicitudes.Where(s => s.ClienteId == clienteId && s.Estado == EstadosSolicitud.Pendiente).ToListAsync(ct);

    public async Task<IReadOnlyList<Oferta>> ListarOfertasEnPendientesDelTecnicoAsync(int tecnicoId, CancellationToken ct = default) =>
        await _context.Ofertas.Where(o => o.TecnicoId == tecnicoId && o.Solicitud.Estado == EstadosSolicitud.Pendiente).ToListAsync(ct);

    public void EliminarOferta(Oferta oferta) => _context.Ofertas.Remove(oferta);

    public async Task<IReadOnlyList<ResenaTecnico>> ListarResenasDeTecnicoAsync(int tecnicoId, int maximo, CancellationToken ct = default) =>
        await _context.Resenas.AsNoTracking()
            .Where(r => r.TecnicoId == tecnicoId)
            .OrderByDescending(r => r.FechaCreacion)
            .Take(maximo)
            .Select(r => new ResenaTecnico(r.Calificacion, r.Comentario, r.FechaCreacion, r.Solicitud.Cliente.Nombre))
            .ToListAsync(ct);

    public Task<int> ContarFinalizadasDelTecnicoAsync(int tecnicoId, CancellationToken ct = default) =>
        _context.Solicitudes.CountAsync(s => s.TecnicoId == tecnicoId && s.Estado == EstadosSolicitud.Finalizada, ct);

    public async Task<decimal> SumarGananciasDelTecnicoAsync(int tecnicoId, CancellationToken ct = default)
    {
        // SQLite no suma decimales en la consulta: se traen los precios y se suman en memoria.
        var precios = await _context.Ofertas.AsNoTracking()
            .Where(o => o.TecnicoId == tecnicoId && o.Aceptada && o.Solicitud.Estado == EstadosSolicitud.Finalizada)
            .Select(o => o.Precio)
            .ToListAsync(ct);
        return precios.Sum();
    }

    public async Task<(IReadOnlyList<Oferta> Items, int Total)> ListarOfertasDelTecnicoAsync(
        int tecnicoId, int pagina, int tamano, CancellationToken ct = default)
    {
        var query = _context.Ofertas.AsNoTracking().Where(o => o.TecnicoId == tecnicoId);
        var total = await query.CountAsync(ct);
        var items = await query
            .Include(o => o.Solicitud).ThenInclude(s => s.Cliente)
            .OrderByDescending(o => o.FechaCreacion)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync(ct);
        return (items, total);
    }

    private IQueryable<Solicitud> ConTodo() =>
        _context.Solicitudes
            .Include(s => s.Cliente)
            .Include(s => s.Tecnico)
            .Include(s => s.Ofertas).ThenInclude(o => o.Tecnico)
            .Include(s => s.Resena)
            .Include(s => s.Archivos)
            .Include(s => s.Historial)
            .AsSplitQuery();
}
