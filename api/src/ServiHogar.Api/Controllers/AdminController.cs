using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Api.Controllers;

/// <summary>Funciones exclusivas del administrador: verificar tecnicos y ver reportes.</summary>
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminController : ControladorBase
{
    private readonly TecnicoService _tecnicos;
    private readonly ReporteService _reportes;

    public AdminController(TecnicoService tecnicos, ReporteService reportes)
    {
        _tecnicos = tecnicos;
        _reportes = reportes;
    }

    /// <summary>Tecnicos paginados. Filtro opcional ?estado=Pendiente|Aprobado|Rechazado.</summary>
    [HttpGet("tecnicos")]
    public async Task<ActionResult<PaginaDto<TecnicoAdminDto>>> ListarTecnicos(
        [FromQuery] string? estado, [FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default) =>
        Ok(await _tecnicos.ListarAsync(estado, pagina, tamano, ct));

    /// <summary>Aprueba o rechaza a un tecnico. Para rechazar se debe enviar el motivo.</summary>
    [HttpPatch("tecnicos/{id:int}/verificar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> VerificarTecnico(int id, [FromBody] VerificarTecnicoDto dto, CancellationToken ct)
    {
        await _tecnicos.VerificarAsync(id, dto, ct);
        return NoContent();
    }

    [HttpGet("reportes/resumen")]
    public async Task<ActionResult<ReporteDto>> Resumen(CancellationToken ct) =>
        Ok(await _reportes.ObtenerResumenAsync(ct));
}

/// <summary>Documentos de verificacion del tecnico (DNI y constancia de oficio).</summary>
[Route("api/tecnicos")]
[Authorize(Roles = Roles.Tecnico)]
public class TecnicosController : ControladorBase
{
    private const long LimiteSubida = 12 * 1024 * 1024;

    private readonly TecnicoService _tecnicos;
    private readonly PerfilService _perfil;

    public TecnicosController(TecnicoService tecnicos, PerfilService perfil)
    {
        _tecnicos = tecnicos;
        _perfil = perfil;
    }

    /// <summary>Resumen del tecnico: trabajos, calificacion y ganancias estimadas.</summary>
    [HttpGet("me/resumen")]
    [ProducesResponseType<ResumenTecnicoDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ResumenTecnicoDto>> Resumen(CancellationToken ct) =>
        Ok(await _perfil.ObtenerResumenAsync(UsuarioActual, ct));

    /// <summary>Ofertas que el tecnico envio, con su resultado (Pendiente, Aceptada o NoSeleccionada).</summary>
    [HttpGet("me/ofertas")]
    [ProducesResponseType<PaginaDto<OfertaEnviadaDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginaDto<OfertaEnviadaDto>>> OfertasEnviadas(
        [FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default) =>
        Ok(await _perfil.ListarOfertasEnviadasAsync(UsuarioActual, pagina, tamano, ct));

    /// <summary>Sube (o reemplaza) las fotos del DNI y de la constancia de oficio. Campos: "dni" y "constancia".</summary>
    [HttpPost("me/documentos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteSubida)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteSubida)]
    public async Task<ActionResult<UsuarioDto>> SubirDocumentos(IFormFile? dni, IFormFile? constancia, CancellationToken ct) =>
        Ok(await _tecnicos.SubirDocumentosAsync(UsuarioActual, AArchivo(dni), AArchivo(constancia), ct));
}

/// <summary>
/// Perfil publico de los tecnicos. Va en un controlador aparte porque TecnicosController
/// exige el rol Tecnico y este lo puede ver cualquier usuario con sesion (cliente, tecnico o admin).
/// </summary>
[Route("api/tecnicos")]
[Authorize]
public class PerfilesTecnicosController : ControladorBase
{
    private readonly PerfilService _perfil;

    public PerfilesTecnicosController(PerfilService perfil) => _perfil = perfil;

    /// <summary>Perfil publico de un tecnico (foto, oficios, calificacion y resenas). Sin correo ni telefono.</summary>
    [HttpGet("{id:int}/perfil")]
    [ProducesResponseType<PerfilTecnicoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PerfilTecnicoDto>> PerfilPublico(int id, CancellationToken ct) =>
        Ok(await _perfil.ObtenerPerfilTecnicoAsync(id, ct));
}

/// <summary>Descarga protegida de archivos (fotos, evidencias y documentos).</summary>
[Route("api/archivos")]
[Authorize]
public class ArchivosController : ControladorBase
{
    private readonly ArchivoService _archivos;

    public ArchivosController(ArchivoService archivos) => _archivos = archivos;

    [HttpGet("{id:int}")]
    [Produces("image/jpeg", "image/png", "image/webp", "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Descargar(int id, CancellationToken ct)
    {
        var archivo = await _archivos.ObtenerAsync(id, UsuarioActual, ct);
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(archivo.Contenido, archivo.ContentType);
    }
}
