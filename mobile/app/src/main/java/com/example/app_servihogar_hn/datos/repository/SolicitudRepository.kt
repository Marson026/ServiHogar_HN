package com.example.app_servihogar_hn.datos.repository

import com.example.app_servihogar_hn.datos.model.*
import com.example.app_servihogar_hn.datos.remote.RetrofitClient
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.MultipartBody
import okhttp3.RequestBody.Companion.toRequestBody

/** Acceso a la API para solicitudes, ofertas, servicio, chat, categorias y reportes. */
class SolicitudRepository {
    private val api = RetrofitClient.api()
    private val texto = "text/plain".toMediaType()

    suspend fun listar(): Resultado<List<SolicitudListado>> =
        llamar({ api.listarSolicitudes() }) { it?.items ?: emptyList() }

    suspend fun cercanas(lat: Double, lng: Double, radioKm: Double): Resultado<List<SolicitudListado>> =
        llamar({ api.solicitudesCercanas(lat, lng, radioKm) }) { it?.items ?: emptyList() }

    suspend fun obtener(id: Int): Resultado<SolicitudDetalle> = llamar { api.obtenerSolicitud(id) }

    /** Envia la solicitud como multipart/form-data con las fotos (ya no en Base64 dentro de un JSON). */
    suspend fun crear(categoria: String, descripcion: String, fotos: List<MultipartBody.Part>, lat: Double?, lng: Double?): Resultado<SolicitudDetalle> =
        llamar {
            api.crearSolicitud(
                categoria.toRequestBody(texto),
                descripcion.toRequestBody(texto),
                lat?.toString()?.toRequestBody(texto),
                lng?.toString()?.toRequestBody(texto),
                fotos
            )
        }

    suspend fun crearOferta(solicitudId: Int, precio: Double, tiempo: String): Resultado<OfertaDto> =
        llamar { api.crearOferta(solicitudId, CrearOfertaRequest(precio, tiempo)) }

    suspend fun aceptarOferta(ofertaId: Int): Resultado<Unit> = llamar({ api.aceptarOferta(ofertaId) }) { }

    suspend fun cancelar(solicitudId: Int, motivo: String): Resultado<Unit> =
        llamar({ api.cancelarSolicitud(solicitudId, MotivoRequest(motivo)) }) { }

    suspend fun republicar(solicitudId: Int): Resultado<SolicitudDetalle> = llamar { api.republicar(solicitudId) }

    suspend fun editarOferta(ofertaId: Int, precio: Double, tiempo: String): Resultado<OfertaDto> =
        llamar { api.editarOferta(ofertaId, CrearOfertaRequest(precio, tiempo)) }

    suspend fun retirarOferta(ofertaId: Int): Resultado<Unit> = llamar({ api.retirarOferta(ofertaId) }) { }

    suspend fun retirarse(solicitudId: Int, motivo: String): Resultado<Unit> =
        llamar({ api.retirarse(solicitudId, MotivoRequest(motivo)) }) { }

    suspend fun conformidad(solicitudId: Int, conforme: Boolean, problema: String?): Resultado<Unit> =
        llamar({ api.conformidad(solicitudId, ConformidadRequest(conforme, problema)) }) { }

    suspend fun actualizarEstado(solicitudId: Int, nuevoEstado: String): Resultado<Unit> =
        llamar({ api.actualizarEstado(solicitudId, ActualizarEstadoRequest(nuevoEstado)) }) { }

    suspend fun crearResena(solicitudId: Int, calificacion: Int, comentario: String): Resultado<Unit> =
        llamar({ api.crearResena(solicitudId, CrearResenaRequest(calificacion, comentario)) }) { }

    suspend fun subirEvidencias(solicitudId: Int, fotos: List<MultipartBody.Part>, notas: String? = null): Resultado<List<ArchivoDto>> =
        llamar({
            api.subirEvidencias(solicitudId, fotos,
                notas?.takeIf { it.isNotBlank() }?.toRequestBody("text/plain".toMediaType()))
        }) { it ?: emptyList() }

    suspend fun listarMensajes(solicitudId: Int): Resultado<List<MensajeDto>> =
        llamar({ api.listarMensajes(solicitudId) }) { it ?: emptyList() }

    suspend fun enviarMensaje(solicitudId: Int, texto: String): Resultado<MensajeDto> =
        llamar { api.enviarMensaje(solicitudId, CrearMensajeRequest(texto)) }

    suspend fun obtenerReportes(): Resultado<ReporteDto> = llamar { api.obtenerReportes() }

    suspend fun listarCategorias(incluirInactivas: Boolean = false): Resultado<List<CategoriaDto>> =
        llamar({ api.listarCategorias(incluirInactivas) }) { it ?: emptyList() }

    suspend fun crearCategoria(nombre: String, precioBase: Double): Resultado<CategoriaDto> =
        llamar { api.crearCategoria(CategoriaDto(0, nombre, precioBase)) }

    suspend fun actualizarCategoria(categoria: CategoriaDto): Resultado<CategoriaDto> =
        llamar { api.actualizarCategoria(categoria.id, categoria) }

    suspend fun desactivarCategoria(id: Int): Resultado<Unit> = llamar({ api.desactivarCategoria(id) }) { }
}
