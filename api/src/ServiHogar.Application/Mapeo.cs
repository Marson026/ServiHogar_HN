using ServiHogar.Domain;

namespace ServiHogar.Application;

/// <summary>Convierte entidades del dominio en DTOs. Las entidades nunca salen directo por la API.</summary>
public static class Mapeo
{
    public static UsuarioDto Usuario(Usuario u) => new()
    {
        Id = u.Id,
        Nombre = u.Nombre,
        Correo = u.Correo,
        Rol = u.Rol,
        EstadoVerificacion = u.EstadoVerificacion,
        MotivoRechazo = u.MotivoRechazo,
        CorreoVerificado = u.CorreoVerificado,
        TienePassword = u.TienePassword,
        DocumentosCompletos =
            u.Documentos.Any(d => d.Tipo == TiposArchivo.DocumentoDni) &&
            u.Documentos.Any(d => d.Tipo == TiposArchivo.ConstanciaOficio),
        Telefono = u.Telefono,
        Direccion = u.Direccion,
        Especialidad = u.Especialidad,
        SobreMi = u.SobreMi,
        Avatar = u.Avatar,
        Disponible = u.Disponible,
        FotoPerfilId = u.FotoPerfilId,
        VinculadoGoogle = u.ProveedoresExternos.Any(p => p.Proveedor == ProveedorExterno.Google),
        FechaRegistro = u.FechaRegistro
    };

    public static ResenaDto? Resena(Resena? r) => r is null ? null : new ResenaDto
    {
        Calificacion = r.Calificacion,
        Comentario = r.Comentario,
        FechaCreacion = r.FechaCreacion
    };

    public static T Listado<T>(Solicitud s) where T : SolicitudListadoDto, new() => new()
    {
        Id = s.Id,
        Categoria = s.Categoria,
        Descripcion = s.Descripcion,
        Estado = s.Estado,
        FechaCreacion = s.FechaCreacion,
        ClienteId = s.ClienteId,
        NombreCliente = s.Cliente?.Nombre ?? "Desconocido",
        TecnicoId = s.TecnicoId,
        NombreTecnico = s.Tecnico?.Nombre,
        FotoClienteId = s.Cliente?.FotoPerfilId,
        AvatarCliente = s.Cliente?.Avatar,
        FotoTecnicoId = s.Tecnico?.FotoPerfilId,
        AvatarTecnico = s.Tecnico?.Avatar,
        CantidadOfertas = s.Ofertas.Count,
        Resena = Resena(s.Resena),
        Vencida = s.Vencida,
        Conformidad = s.Conformidad
    };

    public static ArchivoDto Archivo(Archivo a) => new() { Id = a.Id, Tipo = a.Tipo, FechaSubida = a.FechaSubida };

    public static OfertaDto Oferta(Oferta o, IReadOnlyDictionary<int, CalificacionTecnico> calificaciones)
    {
        calificaciones.TryGetValue(o.TecnicoId, out var calificacion);
        return new OfertaDto
        {
            Id = o.Id,
            Precio = o.Precio,
            TiempoEstimado = o.TiempoEstimado,
            FechaCreacion = o.FechaCreacion,
            TecnicoId = o.TecnicoId,
            NombreTecnico = o.Tecnico?.Nombre ?? "Desconocido",
            FotoTecnicoId = o.Tecnico?.FotoPerfilId,
            AvatarTecnico = o.Tecnico?.Avatar,
            EspecialidadTecnico = o.Tecnico?.Especialidad,
            Aceptada = o.Aceptada,
            CalificacionTecnico = calificacion is null ? null : Math.Round(calificacion.Promedio, 1),
            TotalResenasTecnico = calificacion?.Total ?? 0
        };
    }

    public static MensajeDto Mensaje(Mensaje m) => new()
    {
        Id = m.Id,
        EmisorId = m.EmisorId,
        NombreEmisor = m.Emisor?.Nombre ?? "Desconocido",
        FotoEmisorId = m.Emisor?.FotoPerfilId,
        AvatarEmisor = m.Emisor?.Avatar,
        Texto = m.Texto,
        FechaEnvio = m.FechaEnvio
    };

    public static CategoriaDto Categoria(Categoria c) => new()
    {
        Id = c.Id,
        Nombre = c.Nombre,
        PrecioBase = c.PrecioBase,
        Activa = c.Activa
    };
}
