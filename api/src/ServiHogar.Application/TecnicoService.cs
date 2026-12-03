using ServiHogar.Domain;

namespace ServiHogar.Application;

/// <summary>
/// Verificacion de tecnicos:
///  - El tecnico sube su DNI y su constancia de oficio (fotos).
///  - El administrador revisa los documentos y aprueba o rechaza (con motivo).
///  - Mientras no este Aprobado, la API le responde 403 al intentar ofertar.
/// </summary>
public class TecnicoService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly IArchivoRepository _archivos;
    private readonly IUnidadDeTrabajo _unidad;
    private readonly ArchivoService _archivoService;
    private readonly IAlmacenamientoArchivos _almacenamiento;
    private readonly INotificador _notificador;

    public TecnicoService(
        IUsuarioRepository usuarios,
        IArchivoRepository archivos,
        IUnidadDeTrabajo unidad,
        ArchivoService archivoService,
        IAlmacenamientoArchivos almacenamiento,
        INotificador notificador)
    {
        _usuarios = usuarios;
        _archivos = archivos;
        _unidad = unidad;
        _archivoService = archivoService;
        _almacenamiento = almacenamiento;
        _notificador = notificador;
    }

    public async Task<UsuarioDto> SubirDocumentosAsync(
        UsuarioActual tecnico, ArchivoEntrada? dni, ArchivoEntrada? constancia, CancellationToken ct = default)
    {
        if (!tecnico.EsTecnico)
            throw new AccesoDenegadoException("Solo los tecnicos suben documentos de verificacion.");

        if (dni is null && constancia is null)
            throw new ValidacionException("Documentos", "Debes enviar el DNI, la constancia de oficio o ambos.");

        if (dni is not null) ArchivoService.ValidarImagenes("Dni", new[] { dni });
        if (constancia is not null) ArchivoService.ValidarImagenes("Constancia", new[] { constancia });

        var usuario = await _usuarios.ObtenerPorIdAsync(tecnico.Id, ct)
            ?? throw new NoEncontradoException("Usuario no encontrado.");

        if (usuario.EstadoVerificacion == EstadosVerificacion.Aprobado)
            throw new ReglaNegocioException("Tu cuenta ya esta verificada.");

        if (dni is not null) await ReemplazarAsync(usuario, dni, TiposArchivo.DocumentoDni, ct);
        if (constancia is not null) await ReemplazarAsync(usuario, constancia, TiposArchivo.ConstanciaOficio, ct);

        // Si lo habian rechazado, al subir documentos nuevos vuelve a revision.
        usuario.EstadoVerificacion = EstadosVerificacion.Pendiente;
        usuario.MotivoRechazo = null;
        await _unidad.GuardarCambiosAsync(ct);

        return Mapeo.Usuario(usuario);
    }

    public async Task<PaginaDto<TecnicoAdminDto>> ListarAsync(string? estado, int pagina, int tamano, CancellationToken ct = default)
    {
        if (estado is not null && estado is not (EstadosVerificacion.Pendiente or EstadosVerificacion.Aprobado or EstadosVerificacion.Rechazado))
            throw new ValidacionException("Estado", "El estado debe ser Pendiente, Aprobado o Rechazado.");

        (pagina, tamano) = PaginaDto<TecnicoAdminDto>.Normalizar(pagina, tamano);
        var (items, total) = await _usuarios.ListarTecnicosAsync(estado, pagina, tamano, ct);
        var calificaciones = await _usuarios.ObtenerCalificacionesAsync(items.Select(t => t.Id), ct);

        return new PaginaDto<TecnicoAdminDto>
        {
            Items = items.Select(t =>
            {
                calificaciones.TryGetValue(t.Id, out var c);
                return new TecnicoAdminDto
                {
                    Id = t.Id,
                    Nombre = t.Nombre,
                    Correo = t.Correo,
                    EstadoVerificacion = t.EstadoVerificacion,
                    MotivoRechazo = t.MotivoRechazo,
                    FechaRegistro = t.FechaRegistro,
                    DocumentoDniId = t.Documentos.FirstOrDefault(d => d.Tipo == TiposArchivo.DocumentoDni)?.Id,
                    ConstanciaOficioId = t.Documentos.FirstOrDefault(d => d.Tipo == TiposArchivo.ConstanciaOficio)?.Id,
                    CalificacionPromedio = c is null ? null : Math.Round(c.Promedio, 1),
                    TotalResenas = c?.Total ?? 0
                };
            }).ToList(),
            Pagina = pagina,
            Tamano = tamano,
            Total = total
        };
    }

    public async Task VerificarAsync(int tecnicoId, VerificarTecnicoDto dto, CancellationToken ct = default)
    {
        if (!EstadosVerificacion.EsDecisionValida(dto.Estado))
            throw new ValidacionException("Estado", "El estado debe ser Aprobado o Rechazado.");

        var motivo = dto.Motivo?.Trim();
        if (dto.Estado == EstadosVerificacion.Rechazado && string.IsNullOrWhiteSpace(motivo))
            throw new ValidacionException("Motivo", "Debes indicar el motivo del rechazo.");

        var tecnico = await _usuarios.ObtenerPorIdAsync(tecnicoId, ct);
        if (tecnico is null || tecnico.Rol != Roles.Tecnico)
            throw new NoEncontradoException("Tecnico no encontrado.");

        var tieneDocumentos =
            tecnico.Documentos.Any(d => d.Tipo == TiposArchivo.DocumentoDni) &&
            tecnico.Documentos.Any(d => d.Tipo == TiposArchivo.ConstanciaOficio);

        if (dto.Estado == EstadosVerificacion.Aprobado && !tieneDocumentos)
            throw new ReglaNegocioException("No se puede aprobar: el tecnico no ha subido su DNI y su constancia de oficio.");

        tecnico.EstadoVerificacion = dto.Estado;
        tecnico.MotivoRechazo = dto.Estado == EstadosVerificacion.Rechazado ? motivo : null;
        await _unidad.GuardarCambiosAsync(ct);

        var (titulo, mensaje) = dto.Estado == EstadosVerificacion.Aprobado
            ? ("Cuenta verificada", "Tu cuenta fue aprobada. Ya puedes enviar ofertas.")
            : ("Verificacion rechazada", $"Motivo: {motivo}. Puedes subir tus documentos de nuevo.");
        await _notificador.NotificarAsync(tecnico.Id, titulo, mensaje, new Dictionary<string, string> { ["tipo"] = "verificacion" }, ct);
    }

    private async Task ReemplazarAsync(Usuario usuario, ArchivoEntrada entrada, string tipo, CancellationToken ct)
    {
        var anterior = usuario.Documentos.FirstOrDefault(d => d.Tipo == tipo);
        if (anterior is not null)
        {
            usuario.Documentos.Remove(anterior);
            _archivos.Eliminar(anterior);
            await _almacenamiento.EliminarAsync(anterior.RutaRelativa, ct);
        }

        var archivo = await _archivoService.GuardarImagenAsync(entrada, tipo, usuario.Id, "documentos", ct);
        usuario.Documentos.Add(archivo);
    }
}
