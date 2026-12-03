using ServiHogar.Application;
using ServiHogar.Domain;
using Microsoft.EntityFrameworkCore;

namespace ServiHogar.Infrastructure.Repositorios;

public class TokenRepository : ITokenRepository
{
    private readonly ServiHogarDbContext _context;

    public TokenRepository(ServiHogarDbContext context)
    {
        _context = context;
    }

    public void AgregarRefreshToken(RefreshToken token) => _context.RefreshTokens.Add(token);

    public Task<RefreshToken?> ObtenerRefreshTokenAsync(string tokenHash, CancellationToken ct = default) =>
        _context.RefreshTokens
            .Include(r => r.Usuario)
                .ThenInclude(u => u.Documentos.Where(d =>
                    d.Tipo == TiposArchivo.DocumentoDni || d.Tipo == TiposArchivo.ConstanciaOficio))
            .SingleOrDefaultAsync(r => r.TokenHash == tokenHash, ct);

    public async Task RevocarTodosAsync(int usuarioId, DateTime ahora, CancellationToken ct = default)
    {
        var activos = await _context.RefreshTokens
            .Where(r => r.UsuarioId == usuarioId && r.FechaRevocacion == null)
            .ToListAsync(ct);

        foreach (var token in activos) token.Revocar(ahora);
    }

    public void AgregarCodigo(CodigoVerificacion codigo) => _context.CodigosVerificacion.Add(codigo);

    public Task<CodigoVerificacion?> ObtenerUltimoCodigoAsync(int usuarioId, string tipo, CancellationToken ct = default) =>
        _context.CodigosVerificacion
            .Where(c => c.UsuarioId == usuarioId && c.Tipo == tipo)
            .OrderByDescending(c => c.FechaCreacion)
            .FirstOrDefaultAsync(ct);

    public async Task InvalidarCodigosAsync(int usuarioId, string tipo, CancellationToken ct = default)
    {
        var pendientes = await _context.CodigosVerificacion
            .Where(c => c.UsuarioId == usuarioId && c.Tipo == tipo && !c.Usado)
            .ToListAsync(ct);

        foreach (var codigo in pendientes) codigo.Usado = true;
    }

    public Task<int> ContarCodigosDesdeAsync(int usuarioId, string tipo, DateTime desde, CancellationToken ct = default) =>
        _context.CodigosVerificacion.CountAsync(c => c.UsuarioId == usuarioId && c.Tipo == tipo && c.FechaCreacion >= desde, ct);
}
