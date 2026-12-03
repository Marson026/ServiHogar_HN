using ServiHogar.Domain;

namespace ServiHogar.Application;

/// <summary>Gestion del catalogo de categorias de servicio (solo el administrador puede modificarlo).</summary>
public class CategoriaService
{
    private readonly ICategoriaRepository _repository;
    private readonly IUnidadDeTrabajo _unidad;

    public CategoriaService(ICategoriaRepository repository, IUnidadDeTrabajo unidad)
    {
        _repository = repository;
        _unidad = unidad;
    }

    public async Task<IReadOnlyList<CategoriaDto>> ListarAsync(bool incluirInactivas, CancellationToken ct = default)
    {
        var categorias = await _repository.ListarAsync(incluirInactivas, ct);
        return categorias.Select(Mapeo.Categoria).ToList();
    }

    public async Task<CategoriaDto> CrearAsync(CategoriaDto dto, CancellationToken ct = default)
    {
        var nombre = await ValidarAsync(dto, null, ct);
        var categoria = new Categoria { Nombre = nombre, PrecioBase = dto.PrecioBase, Activa = true };
        _repository.Agregar(categoria);
        await _unidad.GuardarCambiosAsync(ct);
        return Mapeo.Categoria(categoria);
    }

    public async Task<CategoriaDto> ActualizarAsync(int id, CategoriaDto dto, CancellationToken ct = default)
    {
        var categoria = await _repository.ObtenerPorIdAsync(id, ct)
            ?? throw new NoEncontradoException("Categoria no encontrada.");

        categoria.Nombre = await ValidarAsync(dto, id, ct);
        categoria.PrecioBase = dto.PrecioBase;
        categoria.Activa = dto.Activa;
        await _unidad.GuardarCambiosAsync(ct);
        return Mapeo.Categoria(categoria);
    }

    /// <summary>Desactiva la categoria (no se borra porque hay solicitudes que la usan).</summary>
    public async Task DesactivarAsync(int id, CancellationToken ct = default)
    {
        var categoria = await _repository.ObtenerPorIdAsync(id, ct)
            ?? throw new NoEncontradoException("Categoria no encontrada.");

        categoria.Activa = false;
        await _unidad.GuardarCambiosAsync(ct);
    }

    private async Task<string> ValidarAsync(CategoriaDto dto, int? id, CancellationToken ct)
    {
        var errores = new Dictionary<string, string[]>();
        SolicitudReglas.ValidarTexto(dto.Nombre, "Nombre", "El nombre", SolicitudReglas.CategoriaMaxima, errores);

        if (dto.PrecioBase < SolicitudReglas.PrecioMinimo || dto.PrecioBase > SolicitudReglas.PrecioMaximo)
            errores["PrecioBase"] = new[] { "El precio base debe estar entre 1 y 100000 Lempiras." };

        ValidacionException.LanzarSiHayErrores(errores);

        var nombre = dto.Nombre.Trim();
        if (await _repository.ExisteNombreAsync(nombre, id, ct))
            throw new ReglaNegocioException("Ya existe una categoria con ese nombre.");

        return nombre;
    }
}
