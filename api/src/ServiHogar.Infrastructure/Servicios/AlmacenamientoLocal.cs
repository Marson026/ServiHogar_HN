using ServiHogar.Application;

namespace ServiHogar.Infrastructure.Servicios;

/// <summary>
/// Guarda los archivos en una carpeta del servidor (App_Data/uploads por defecto).
/// Esa carpeta NO es publica: los archivos solo se descargan por GET /api/archivos/{id},
/// que revisa permisos. Si mas adelante se quiere usar Amazon S3, basta con crear otra clase
/// que implemente IAlmacenamientoArchivos; el resto del codigo no cambia.
/// </summary>
public sealed class AlmacenamientoLocal : IAlmacenamientoArchivos
{
    private readonly string _raiz;

    public AlmacenamientoLocal(string raiz)
    {
        _raiz = Path.GetFullPath(raiz);
        Directory.CreateDirectory(_raiz);
    }

    public async Task<string> GuardarAsync(Stream contenido, string extension, string carpeta, CancellationToken ct = default)
    {
        // Nombre aleatorio: evita choques y que alguien adivine o sobrescriba archivos.
        var rutaRelativa = Path.Combine(carpeta, DateTime.UtcNow.ToString("yyyyMM"), $"{Guid.NewGuid():N}{extension}");
        var rutaCompleta = RutaSegura(rutaRelativa);

        Directory.CreateDirectory(Path.GetDirectoryName(rutaCompleta)!);
        await using var destino = File.Create(rutaCompleta);
        await contenido.CopyToAsync(destino, ct);

        return rutaRelativa.Replace('\\', '/');
    }

    public Task<Stream?> AbrirAsync(string rutaRelativa, CancellationToken ct = default)
    {
        var ruta = RutaSegura(rutaRelativa);
        Stream? stream = File.Exists(ruta) ? File.OpenRead(ruta) : null;
        return Task.FromResult(stream);
    }

    public Task EliminarAsync(string rutaRelativa, CancellationToken ct = default)
    {
        var ruta = RutaSegura(rutaRelativa);
        if (File.Exists(ruta)) File.Delete(ruta);
        return Task.CompletedTask;
    }

    /// <summary>Impide rutas como "../../appsettings.json" (path traversal).</summary>
    private string RutaSegura(string rutaRelativa)
    {
        var completa = Path.GetFullPath(Path.Combine(_raiz, rutaRelativa));
        if (!completa.StartsWith(_raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Ruta de archivo no permitida.");
        return completa;
    }
}
