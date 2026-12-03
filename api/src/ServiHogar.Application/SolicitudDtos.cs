using System.ComponentModel.DataAnnotations;

namespace ServiHogar.Application;

/// <summary>Campos de texto de la peticion multipart para crear una solicitud (las fotos llegan aparte).</summary>
public class CrearSolicitudDto
{
    // Los limites reales (50 / 500 caracteres) los valida SolicitudReglas contando caracteres reales
    // (un emoji cuenta como 1). Aqui solo hay un tope de seguridad del doble.
    [Required(ErrorMessage = "La categoria es obligatoria.")]
    [StringLength(100, ErrorMessage = "La categoria es demasiado larga.")]
    public string Categoria { get; set; } = string.Empty;

    [Required(ErrorMessage = "La descripcion es obligatoria.")]
    [StringLength(1000, ErrorMessage = "La descripcion debe tener como maximo 500 caracteres.")]
    public string Descripcion { get; set; } = string.Empty;

    [Range(-90, 90, ErrorMessage = "La latitud debe estar entre -90 y 90.")]
    public double? Latitud { get; set; }

    [Range(-180, 180, ErrorMessage = "La longitud debe estar entre -180 y 180.")]
    public double? Longitud { get; set; }
}

public class CrearOfertaDto
{
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    [Range(1, 100000, ErrorMessage = "El precio debe estar entre 1 y 100000 Lempiras.")]
    public decimal Precio { get; set; }

    /// <summary>Formato hh:mm, por ejemplo 02:30.</summary>
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    public string TiempoEstimado { get; set; } = string.Empty;
}

public class CrearResenaDto
{
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    [Range(1, 5, ErrorMessage = "La calificacion debe estar entre 1 y 5.")]
    public int Calificacion { get; set; }

    [StringLength(1000, ErrorMessage = "El comentario debe tener como maximo 500 caracteres.")]
    public string? Comentario { get; set; }
}

public class ActualizarEstadoDto
{
    /// <summary>EnCamino, EnProceso o Finalizada (tecnico).</summary>
    [Required(ErrorMessage = "Este dato es obligatorio.")]
    public string NuevoEstado { get; set; } = string.Empty;
}

public class CrearMensajeDto
{
    [Required(ErrorMessage = "El mensaje no puede estar vacio.")]
    [StringLength(2000, ErrorMessage = "El mensaje debe tener como maximo 1000 caracteres.")]
    public string Texto { get; set; } = string.Empty;
}

public class ResenaDto
{
    public int Calificacion { get; set; }
    public string Comentario { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
}

public class SolicitudListadoDto
{
    public int Id { get; set; }
    public string Categoria { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public int ClienteId { get; set; }
    public string NombreCliente { get; set; } = string.Empty;
    public int? TecnicoId { get; set; }
    public string? NombreTecnico { get; set; }
    public int? FotoClienteId { get; set; }
    public string? AvatarCliente { get; set; }
    public int? FotoTecnicoId { get; set; }
    public string? AvatarTecnico { get; set; }
    public int CantidadOfertas { get; set; }
    public ResenaDto? Resena { get; set; }

    /// <summary>Cancelada sola por pasar 7 dias sin elegir tecnico (se puede republicar).</summary>
    public bool Vencida { get; set; }

    /// <summary>Respuesta del cliente al terminar: Conforme, Problema o null (aun no responde).</summary>
    public string? Conformidad { get; set; }
}

public class SolicitudCercanaDto : SolicitudListadoDto
{
    public double DistanciaKm { get; set; }
    public bool YaOferte { get; set; }
}

public class OfertaDto
{
    public int Id { get; set; }
    public decimal Precio { get; set; }
    public string TiempoEstimado { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public int TecnicoId { get; set; }
    public string NombreTecnico { get; set; } = string.Empty;
    public int? FotoTecnicoId { get; set; }
    public string? AvatarTecnico { get; set; }
    public string? EspecialidadTecnico { get; set; }
    public bool Aceptada { get; set; }

    /// <summary>Promedio de estrellas del tecnico (null si aun no tiene resenas).</summary>
    public double? CalificacionTecnico { get; set; }
    public int TotalResenasTecnico { get; set; }
}

public class ArchivoDto
{
    public int Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public DateTime FechaSubida { get; set; }
}

public class HistorialEstadoDto
{
    public string Estado { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public string? Motivo { get; set; }
}

/// <summary>Cancelar o retirarse del servicio: el motivo es obligatorio (5 a 300 caracteres).</summary>
public class MotivoDto
{
    public string? Motivo { get; set; }
}

/// <summary>"¿El trabajo quedo bien?": Conforme = true, o false con la descripcion del problema.</summary>
public class ConformidadDto
{
    public bool Conforme { get; set; }
    public string? Problema { get; set; }
}

public class SolicitudDetalleDto : SolicitudListadoDto
{
    public double? Latitud { get; set; }
    public double? Longitud { get; set; }
    public DateTime? FechaActualizacion { get; set; }
    public List<ArchivoDto> Fotos { get; set; } = new();
    public List<ArchivoDto> Evidencias { get; set; } = new();
    public List<OfertaDto> Ofertas { get; set; } = new();
    public List<HistorialEstadoDto> Historial { get; set; } = new();
    public bool PuedeChatear { get; set; }

    /// <summary>Notas del tecnico sobre el trabajo (se muestran junto a la evidencia).</summary>
    public string? NotasTecnico { get; set; }

    public bool PuedeSubirEvidencias { get; set; }
    public DateTime? FechaFinalizacion { get; set; }

    /// <summary>Hasta cuando siguen abiertos el chat y las evidencias (48 h despues de finalizar).</summary>
    public DateTime? FechaCierre { get; set; }
    public string? ProblemaReportado { get; set; }
    public string? MotivoCancelacion { get; set; }
}

public class MensajeDto
{
    public int Id { get; set; }
    public int EmisorId { get; set; }
    public string NombreEmisor { get; set; } = string.Empty;
    public int? FotoEmisorId { get; set; }
    public string? AvatarEmisor { get; set; }
    public string Texto { get; set; } = string.Empty;
    public DateTime FechaEnvio { get; set; }
}

public class CategoriaDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 50 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Range(1, 100000, ErrorMessage = "El precio base debe estar entre 1 y 100000 Lempiras.")]
    public decimal PrecioBase { get; set; }

    public bool Activa { get; set; } = true;
}

public class ReporteDto
{
    public int TotalSolicitudes { get; set; }
    public int SolicitudesPendientes { get; set; }
    public int SolicitudesEnProceso { get; set; }
    public int SolicitudesFinalizadas { get; set; }
    public int SolicitudesCanceladas { get; set; }
    public int TotalClientes { get; set; }
    public int TotalTecnicos { get; set; }
    public int TecnicosPendientes { get; set; }
    public decimal IngresosTotales { get; set; }
    public double? CalificacionPromedio { get; set; }
    public List<ConteoCategoriaDto> SolicitudesPorCategoria { get; set; } = new();
}

public class ConteoCategoriaDto
{
    public string Categoria { get; set; } = string.Empty;
    public int Cantidad { get; set; }
}
