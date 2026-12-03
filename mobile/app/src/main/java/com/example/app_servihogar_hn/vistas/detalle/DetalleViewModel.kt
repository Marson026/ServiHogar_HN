package com.example.app_servihogar_hn.vistas.detalle

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import com.example.app_servihogar_hn.datos.model.MensajeDto
import com.example.app_servihogar_hn.datos.model.SolicitudDetalle
import com.example.app_servihogar_hn.datos.repository.Resultado
import com.example.app_servihogar_hn.datos.repository.SolicitudRepository
import com.example.app_servihogar_hn.utilidades.CacheLocal
import com.example.app_servihogar_hn.utilidades.ColaEnvios
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.vistas.comun.BaseViewModel
import com.example.app_servihogar_hn.vistas.comun.Evento
import com.google.gson.reflect.TypeToken
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.launch
import okhttp3.MultipartBody

/**
 * ViewModel del detalle de una solicitud (ofertas, seguimiento, evidencias, resena) y del chat.
 *  - Muestra al instante la copia local (CacheLocal) y luego la actualiza con el servidor.
 *  - Sin internet, los mensajes, la calificacion y la oferta quedan en la cola (ColaEnvios)
 *    y se envian solos cuando vuelve la conexion.
 */
class DetalleViewModel : BaseViewModel() {

    private val repo = SolicitudRepository()

    private val _detalle = MutableLiveData<SolicitudDetalle>()
    val detalle: LiveData<SolicitudDetalle> = _detalle

    private val _mensajes = MutableLiveData<List<MensajeDto>>()
    val mensajes: LiveData<List<MensajeDto>> = _mensajes

    /** Algo quedo guardado para enviarse al volver la conexion. */
    private val _encolado = MutableLiveData<Evento<String>>()
    val encolado: LiveData<Evento<String>> = _encolado

    private var solicitudId = 0

    fun cargar(id: Int, silencioso: Boolean = false) {
        solicitudId = id
        if (_detalle.value == null) {
            CacheLocal.leer<SolicitudDetalle>("detalle_$id", SolicitudDetalle::class.java)?.let { _detalle.value = it }
        }
        ejecutar({ repo.obtener(id) }, silencioso = silencioso) {
            CacheLocal.guardar("detalle_$id", it)
            if (it != _detalle.value) _detalle.value = it
        }
    }

    private fun accion(operacion: suspend () -> Resultado<*>, exito: String, sinConexion: (() -> Unit)? = null) =
        ejecutar({ operacion() }, alError = { e ->
            if (e.sinConexion && sinConexion != null) sinConexion() else avisar(e.mensaje)
        }) {
            avisar(exito)
            cargar(solicitudId)
        }

    private fun encolar(texto: String) {
        avisar(texto)
        _encolado.value = Evento(texto)
    }

    fun crearOferta(precio: Double, tiempo: String) {
        val formatoTiempo = Regex("^([01]?\\d|2[0-3]):[0-5]\\d$")
        when {
            precio <= 0 -> return avisar("El precio debe ser mayor a 0")
            !tiempo.matches(formatoTiempo) -> return avisar("El tiempo debe tener el formato hh:mm")
        }
        accion({ repo.crearOferta(solicitudId, precio, tiempo) }, "Oferta enviada") {
            ColaEnvios.agregar(ColaEnvios.Tipo.OFERTA, solicitudId, tiempo, precio)
            encolar("Sin internet: tu oferta se enviará al volver la conexión (si la solicitud sigue disponible).")
        }
    }

    fun aceptarOferta(ofertaId: Int) = accion({ repo.aceptarOferta(ofertaId) }, "Oferta aceptada. El técnico fue notificado.")

    fun cancelar(motivo: String) = accion({ repo.cancelar(solicitudId, motivo) }, "Solicitud cancelada")

    fun republicar() = accion({ repo.republicar(solicitudId) }, "Solicitud publicada de nuevo. Los técnicos cercanos la verán.")

    fun retirarse(motivo: String) =
        accion({ repo.retirarse(solicitudId, motivo) }, "Te retiraste del servicio. Avisamos al cliente.")

    fun editarOferta(ofertaId: Int, precio: Double, tiempo: String) =
        accion({ repo.editarOferta(ofertaId, precio, tiempo) }, "Oferta actualizada")

    fun retirarOferta(ofertaId: Int) = accion({ repo.retirarOferta(ofertaId) }, "Retiraste tu oferta")

    /** "¿El trabajo quedo bien?". [alConfirmar] se llama si el cliente dijo que si (para abrir la calificacion). */
    fun conformidad(conforme: Boolean, problema: String? = null, alConfirmar: () -> Unit = {}) {
        if (!conforme && (problema?.trim()?.length ?: 0) < 10) return avisar("Describe el problema (mínimo 10 caracteres)")
        ejecutar({ repo.conformidad(solicitudId, conforme, problema?.trim()) }) {
            avisar(if (conforme) "¡Gracias por confirmar!" else "Reporte enviado. El técnico y soporte fueron notificados; el chat sigue abierto 48 h.")
            cargar(solicitudId)
            if (conforme) alConfirmar()
        }
    }

    fun avanzarEstado(nuevoEstado: String) = accion({ repo.actualizarEstado(solicitudId, nuevoEstado) }, "Estado actualizado")

    fun calificar(estrellas: Int, comentario: String) {
        if (estrellas !in 1..5) return avisar("Selecciona entre 1 y 5 estrellas")
        accion({ repo.crearResena(solicitudId, estrellas, comentario) }, "Gracias por tu calificación") {
            ColaEnvios.agregar(ColaEnvios.Tipo.RESENA, solicitudId, comentario, estrellas.toDouble())
            encolar("Sin internet: tu calificación se enviará al volver la conexión.")
        }
    }

    fun subirEvidencias(fotos: List<MultipartBody.Part>, notas: String? = null) {
        if ((notas?.length ?: 0) > 500) return avisar("Las notas pueden tener máximo 500 caracteres")
        accion({ repo.subirEvidencias(solicitudId, fotos, notas) }, "Evidencia subida. El cliente fue notificado.")
    }

    // ---------------- Chat ----------------

    /** Mensajes del servidor + los mios que aun esperan internet (se ven con un reloj). */
    private fun conPendientes(servidor: List<MensajeDto>): List<MensajeDto> =
        servidor + ColaEnvios.mensajesPendientes(solicitudId).map {
            MensajeDto(-1, TokenManager.usuarioId, "", texto = it.texto.orEmpty(), fechaEnvio = it.fecha, pendiente = true)
        }

    private var ultimosDelServidor: List<MensajeDto> = emptyList()

    fun cargarMensajes(id: Int, silencioso: Boolean = false) {
        solicitudId = id
        if (_mensajes.value == null) {
            CacheLocal.leer<List<MensajeDto>>("chat_$id", object : TypeToken<List<MensajeDto>>() {}.type)?.let {
                ultimosDelServidor = it
                _mensajes.value = conPendientes(it)
            }
        }
        ejecutar({ repo.listarMensajes(id) }, silencioso = silencioso) {
            ultimosDelServidor = it
            CacheLocal.guardar("chat_$id", it)
            val todos = conPendientes(it)
            if (todos != _mensajes.value) _mensajes.value = todos
        }
    }

    /**
     * Envio instantaneo: el mensaje aparece de inmediato con ⏱ y se borra la caja de texto.
     * - Si el servidor lo guarda: se ve con ✓.
     * - Sin internet: queda en la cola y se envia solo al volver la conexion.
     * - Si el servidor lo rechaza (chat cerrado...): se quita y se devuelve el texto con [alRechazar].
     */
    fun enviarMensaje(texto: String, alRechazar: (String) -> Unit = {}) {
        val limpio = texto.trim()
        if (limpio.isBlank()) return
        val provisional = MensajeDto(-2, TokenManager.usuarioId, "", texto = limpio,
            fechaEnvio = java.text.SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss", java.util.Locale.US)
                .apply { timeZone = java.util.TimeZone.getTimeZone("UTC") }.format(java.util.Date()),
            pendiente = true)
        _mensajes.value = _mensajes.value.orEmpty() + provisional

        viewModelScope.launch {
            when (val r = repo.enviarMensaje(solicitudId, limpio)) {
                is Resultado.Ok -> cargarMensajes(solicitudId, silencioso = true)
                is Resultado.Error -> if (r.sinConexion) {
                    ColaEnvios.agregar(ColaEnvios.Tipo.MENSAJE, solicitudId, limpio)
                    _mensajes.value = conPendientes(ultimosDelServidor)
                    avisar("Sin internet: el mensaje se enviará al volver la conexión ⏱")
                } else {
                    _mensajes.value = _mensajes.value.orEmpty() - provisional
                    avisar(r.mensaje)
                    alRechazar(limpio)
                }
            }
        }
    }
}
