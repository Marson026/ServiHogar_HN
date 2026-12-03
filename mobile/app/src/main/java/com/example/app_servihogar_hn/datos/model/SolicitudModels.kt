package com.example.app_servihogar_hn.datos.model

data class ResenaDto(val calificacion: Int, val comentario: String)

data class SolicitudListado(
    val id: Int,
    val categoria: String,
    val descripcion: String,
    val estado: String,
    val fechaCreacion: String,
    val clienteId: Int,
    val nombreCliente: String,
    val tecnicoId: Int?,
    val nombreTecnico: String?,
    val cantidadOfertas: Int = 0,
    val resena: ResenaDto? = null,
    val fotoClienteId: Int? = null,
    val avatarCliente: String? = null,
    val fotoTecnicoId: Int? = null,
    val avatarTecnico: String? = null,
    // Solo vienen en /api/solicitudes/cercanas
    val distanciaKm: Double? = null,
    val yaOferte: Boolean = false,
    /** Cancelada sola por pasar 7 dias sin elegir tecnico (se puede republicar). */
    val vencida: Boolean = false,
    /** Respuesta del cliente al terminar: "Conforme", "Problema" o null. */
    val conformidad: String? = null
)

data class OfertaDto(
    val id: Int,
    val precio: Double,
    val tiempoEstimado: String,
    val tecnicoId: Int,
    val nombreTecnico: String,
    val aceptada: Boolean,
    val calificacionTecnico: Double?,
    val totalResenasTecnico: Int,
    val fotoTecnicoId: Int? = null,
    val avatarTecnico: String? = null,
    val especialidadTecnico: String? = null
)

data class ArchivoDto(val id: Int, val tipo: String, val fechaSubida: String)

data class HistorialEstadoDto(val estado: String, val fecha: String, val motivo: String? = null)

data class SolicitudDetalle(
    val id: Int,
    val categoria: String,
    val descripcion: String,
    val estado: String,
    val fechaCreacion: String,
    val latitud: Double?,
    val longitud: Double?,
    val clienteId: Int,
    val nombreCliente: String,
    val tecnicoId: Int?,
    val nombreTecnico: String?,
    val fotos: List<ArchivoDto>,
    val evidencias: List<ArchivoDto>,
    val ofertas: List<OfertaDto>,
    val historial: List<HistorialEstadoDto>,
    val resena: ResenaDto?,
    val puedeChatear: Boolean,
    val notasTecnico: String? = null,
    val fotoClienteId: Int? = null,
    val avatarCliente: String? = null,
    val fotoTecnicoId: Int? = null,
    val avatarTecnico: String? = null,
    val cantidadOfertas: Int = 0,
    val vencida: Boolean = false,
    val conformidad: String? = null,
    val puedeSubirEvidencias: Boolean = false,
    val fechaFinalizacion: String? = null,
    /** Hasta cuando siguen abiertos el chat y las evidencias (48 h despues de finalizar). */
    val fechaCierre: String? = null,
    val problemaReportado: String? = null,
    val motivoCancelacion: String? = null
)

data class MotivoRequest(val motivo: String)

data class ConformidadRequest(val conforme: Boolean, val problema: String? = null)

data class CrearOfertaRequest(val precio: Double, val tiempoEstimado: String)

data class ActualizarEstadoRequest(val nuevoEstado: String)

data class CrearResenaRequest(val calificacion: Int, val comentario: String)

data class CrearMensajeRequest(val texto: String)

data class MensajeDto(
    val id: Int,
    val emisorId: Int,
    val nombreEmisor: String,
    val fotoEmisorId: Int? = null,
    val avatarEmisor: String? = null,
    val texto: String,
    val fechaEnvio: String,
    /** Solo en el telefono: mensaje que aun no llega al servidor (se dibuja con ⏱). */
    val pendiente: Boolean = false
)

data class ConteoCategoriaDto(val categoria: String, val cantidad: Int)

data class ReporteDto(
    val totalSolicitudes: Int,
    val solicitudesPendientes: Int,
    val solicitudesEnProceso: Int,
    val solicitudesFinalizadas: Int,
    val solicitudesCanceladas: Int,
    val totalClientes: Int,
    val totalTecnicos: Int,
    val tecnicosPendientes: Int,
    val ingresosTotales: Double,
    val calificacionPromedio: Double?,
    val solicitudesPorCategoria: List<ConteoCategoriaDto>
)

data class CategoriaDto(val id: Int, val nombre: String, val precioBase: Double, val activa: Boolean = true)

/** Estados de la solicitud: deben coincidir con EstadosSolicitud.cs de la API. */
object Estados {
    const val PENDIENTE = "Pendiente"
    const val ACEPTADA = "Aceptada"
    const val EN_CAMINO = "EnCamino"
    const val EN_PROCESO = "EnProceso"
    const val FINALIZADA = "Finalizada"
    const val CANCELADA = "Cancelada"

    /** Texto amigable para mostrar en pantalla. */
    fun texto(estado: String) = when (estado) {
        EN_CAMINO -> "En camino"
        EN_PROCESO -> "En proceso"
        else -> estado
    }

    /** Siguiente paso que puede marcar el tecnico (null si ya no hay). */
    fun siguienteDelTecnico(estado: String) = when (estado) {
        ACEPTADA -> EN_CAMINO
        EN_CAMINO -> EN_PROCESO
        EN_PROCESO -> FINALIZADA
        else -> null
    }
}
