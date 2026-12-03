using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using ServiHogar.Application;

namespace ServiHogar.Api.Controllers;

/// <summary>
/// Base comun de los controladores: lee el usuario del token JWT y define que todas las
/// respuestas son JSON. Los controladores no tienen try/catch: los errores los traduce
/// GlobalExceptionHandler al codigo HTTP correcto.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ControladorBase : ControllerBase
{
    protected UsuarioActual UsuarioActual
    {
        get
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var rol = User.FindFirstValue(ClaimTypes.Role);
            if (!int.TryParse(id, out var usuarioId) || string.IsNullOrEmpty(rol))
                throw new NoAutorizadoException("Token sin datos de usuario.");
            return new UsuarioActual(usuarioId, rol);
        }
    }

    /// <summary>Convierte los IFormFile de ASP.NET al tipo neutro que usa la capa de Aplicacion.</summary>
    protected static List<ArchivoEntrada> AArchivos(IEnumerable<IFormFile>? archivos) =>
        archivos?.Where(f => f is not null)
            .Select(f => new ArchivoEntrada(f.FileName, f.ContentType, f.Length, f.OpenReadStream))
            .ToList() ?? new List<ArchivoEntrada>();

    protected static ArchivoEntrada? AArchivo(IFormFile? archivo) =>
        archivo is null ? null : new ArchivoEntrada(archivo.FileName, archivo.ContentType, archivo.Length, archivo.OpenReadStream);
}
