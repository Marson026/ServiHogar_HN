using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Api.Controllers;

/// <summary>Solicitudes de servicio: crear, listar, buscar cercanas, ofertar, cancelar y chat.</summary>
[Route("api/solicitudes")]
[Authorize]
public class SolicitudesController : ControladorBase
{
    private const long LimiteSubida = 30 * 1024 * 1024; // 5 fotos de 5 MB + margen

    private readonly SolicitudService _service;

    public SolicitudesController(SolicitudService service)
    {
        _service = service;
    }

    /// <summary>Listado paginado. Cliente: sus solicitudes. Tecnico: sus servicios y ofertas. Admin: todas.</summary>
    [HttpGet]
    public async Task<ActionResult<PaginaDto<SolicitudListadoDto>>> Listar(
        [FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default) =>
        Ok(await _service.ListarAsync(UsuarioActual, pagina, tamano, ct));

    /// <summary>Solicitudes pendientes cerca del tecnico, ordenadas por distancia.</summary>
    [HttpGet("cercanas")]
    [Authorize(Roles = Roles.Tecnico)]
    public async Task<ActionResult<PaginaDto<SolicitudCercanaDto>>> Cercanas(
        [FromQuery] double lat, [FromQuery] double lng, [FromQuery] double radioKm = 10,
        [FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default) =>
        Ok(await _service.ListarCercanasAsync(UsuarioActual, lat, lng, radioKm, pagina, tamano, ct));

    [HttpGet("{id:int}")]
    [ProducesResponseType<SolicitudDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SolicitudDetalleDto>> ObtenerPorId(int id, CancellationToken ct) =>
        Ok(await _service.ObtenerDetalleAsync(id, UsuarioActual, ct));

    /// <summary>Crea una solicitud (multipart/form-data): categoria, descripcion, latitud, longitud y hasta 5 fotos.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Cliente)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteSubida)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteSubida)]
    [ProducesResponseType<SolicitudDetalleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SolicitudDetalleDto>> Crear(
        [FromForm] CrearSolicitudDto dto, [FromForm] List<IFormFile>? fotos, CancellationToken ct)
    {
        var solicitud = await _service.CrearAsync(dto, AArchivos(fotos), UsuarioActual, ct);
        return CreatedAtAction(nameof(ObtenerPorId), new { id = solicitud.Id }, solicitud);
    }

    /// <summary>El tecnico (verificado) envia una oferta. 403 si su cuenta aun no fue aprobada.</summary>
    [HttpPost("{id:int}/ofertas")]
    [Authorize(Roles = Roles.Tecnico)]
    [ProducesResponseType<OfertaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OfertaDto>> CrearOferta(int id, [FromBody] CrearOfertaDto dto, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _service.CrearOfertaAsync(id, dto, UsuarioActual, ct));

    /// <summary>
    /// Cancela con motivo obligatorio: { "motivo": "..." }.
    /// Cliente dueno: Pendiente, Aceptada o EnCamino. Administrador: cualquier estado no final.
    /// </summary>
    [HttpPost("{id:int}/cancelar")]
    [Authorize(Roles = Roles.Cliente + "," + Roles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancelar(int id, [FromBody] MotivoDto? dto, CancellationToken ct)
    {
        await _service.CancelarAsync(id, dto?.Motivo, UsuarioActual, ct);
        return NoContent();
    }

    /// <summary>Vuelve a publicar una solicitud vencida (7 dias sin elegir tecnico). Las ofertas viejas se descartan.</summary>
    [HttpPost("{id:int}/republicar")]
    [Authorize(Roles = Roles.Cliente)]
    [ProducesResponseType<SolicitudDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SolicitudDetalleDto>> Republicar(int id, CancellationToken ct) =>
        Ok(await _service.RepublicarAsync(id, UsuarioActual, ct));

    [HttpGet("{id:int}/mensajes")]
    public async Task<ActionResult<IReadOnlyList<MensajeDto>>> ListarMensajes(int id, CancellationToken ct) =>
        Ok(await _service.ListarMensajesAsync(id, UsuarioActual, ct));

    [HttpPost("{id:int}/mensajes")]
    [Authorize(Roles = Roles.Cliente + "," + Roles.Tecnico)]
    [ProducesResponseType<MensajeDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<MensajeDto>> EnviarMensaje(int id, [FromBody] CrearMensajeDto dto, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _service.EnviarMensajeAsync(id, dto, UsuarioActual, ct));
}

/// <summary>Ofertas: el cliente acepta; el tecnico edita o retira la suya mientras el cliente no elija.</summary>
[Route("api/ofertas")]
[Authorize]
public class OfertasController : ControladorBase
{
    private readonly SolicitudService _service;

    public OfertasController(SolicitudService service) => _service = service;

    /// <summary>El tecnico corrige el precio o el tiempo de su oferta (solo si la solicitud sigue Pendiente).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Tecnico)]
    [ProducesResponseType<OfertaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OfertaDto>> Editar(int id, [FromBody] CrearOfertaDto dto, CancellationToken ct) =>
        Ok(await _service.EditarOfertaAsync(id, dto, UsuarioActual, ct));

    /// <summary>El tecnico retira su oferta (solo si la solicitud sigue Pendiente).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Tecnico)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Retirar(int id, CancellationToken ct)
    {
        await _service.RetirarOfertaAsync(id, UsuarioActual, ct);
        return NoContent();
    }

    /// <summary>Solo el cliente dueno de la solicitud puede aceptar. Asigna el tecnico.</summary>
    [HttpPost("{id:int}/aceptar")]
    [Authorize(Roles = Roles.Cliente)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Aceptar(int id, CancellationToken ct)
    {
        await _service.AceptarOfertaAsync(id, UsuarioActual, ct);
        return NoContent();
    }
}

/// <summary>
/// Gestion del servicio una vez aceptado. El {id} es el mismo Id de la solicitud.
/// </summary>
[Route("api/servicios")]
[Authorize]
public class ServiciosController : ControladorBase
{
    private const long LimiteSubida = 30 * 1024 * 1024;

    private readonly SolicitudService _service;

    public ServiciosController(SolicitudService service) => _service = service;

    /// <summary>El tecnico asignado avanza el estado: EnCamino -> EnProceso -> Finalizada.</summary>
    [HttpPatch("{id:int}/estado")]
    [Authorize(Roles = Roles.Tecnico)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ActualizarEstado(int id, [FromBody] ActualizarEstadoDto dto, CancellationToken ct)
    {
        await _service.CambiarEstadoServicioAsync(id, dto.NuevoEstado, UsuarioActual, ct);
        return NoContent();
    }

    /// <summary>El tecnico asignado no podra asistir (Aceptada o EnCamino): { "motivo": "..." }. Vuelve a Pendiente.</summary>
    [HttpPost("{id:int}/retirarse")]
    [Authorize(Roles = Roles.Tecnico)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Retirarse(int id, [FromBody] MotivoDto? dto, CancellationToken ct)
    {
        await _service.RetirarseAsync(id, dto?.Motivo, UsuarioActual, ct);
        return NoContent();
    }

    /// <summary>El cliente responde "¿El trabajo quedo bien?": { "conforme": true } o { "conforme": false, "problema": "..." }.</summary>
    [HttpPost("{id:int}/conformidad")]
    [Authorize(Roles = Roles.Cliente)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Conformidad(int id, [FromBody] ConformidadDto dto, CancellationToken ct)
    {
        await _service.RegistrarConformidadAsync(id, dto, UsuarioActual, ct);
        return NoContent();
    }

    /// <summary>El tecnico asignado sube fotos de evidencia (multipart, campo "fotos") y opcionalmente "notas".</summary>
    [HttpPost("{id:int}/evidencias")]
    [Authorize(Roles = Roles.Tecnico)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteSubida)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteSubida)]
    [ProducesResponseType<List<ArchivoDto>>(StatusCodes.Status201Created)]
    public async Task<ActionResult<List<ArchivoDto>>> SubirEvidencias(
        int id, [FromForm] List<IFormFile>? fotos, [FromForm] string? notas, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _service.SubirEvidenciasAsync(id, AArchivos(fotos), notas, UsuarioActual, ct));

    /// <summary>El cliente califica al tecnico (1 a 5 estrellas) cuando el servicio esta Finalizado.</summary>
    [HttpPost("{id:int}/resena")]
    [Authorize(Roles = Roles.Cliente)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Calificar(int id, [FromBody] CrearResenaDto dto, CancellationToken ct)
    {
        await _service.CalificarAsync(id, dto, UsuarioActual, ct);
        return StatusCode(StatusCodes.Status201Created, new MensajeRespuestaDto("Resena registrada."));
    }
}
