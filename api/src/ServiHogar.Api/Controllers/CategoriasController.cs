using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Api.Controllers;

/// <summary>Catalogo de categorias. Cualquiera puede consultarlo; solo el Admin lo modifica.</summary>
[Route("api/categorias")]
public class CategoriasController : ControladorBase
{
    private readonly CategoriaService _service;

    public CategoriasController(CategoriaService service)
    {
        _service = service;
    }

    /// <summary>Categorias activas. El admin puede pedir tambien las inactivas con ?incluirInactivas=true.</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CategoriaDto>>> Listar([FromQuery] bool incluirInactivas, CancellationToken ct) =>
        Ok(await _service.ListarAsync(incluirInactivas && User.IsInRole(Roles.Admin), ct));

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType<CategoriaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoriaDto>> Crear([FromBody] CategoriaDto dto, CancellationToken ct)
    {
        var categoria = await _service.CrearAsync(dto, ct);
        return StatusCode(StatusCodes.Status201Created, categoria);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<CategoriaDto>> Actualizar(int id, [FromBody] CategoriaDto dto, CancellationToken ct) =>
        Ok(await _service.ActualizarAsync(id, dto, ct));

    /// <summary>Desactiva la categoria (no la borra porque hay solicitudes que la usan).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Desactivar(int id, CancellationToken ct)
    {
        await _service.DesactivarAsync(id, ct);
        return NoContent();
    }
}
