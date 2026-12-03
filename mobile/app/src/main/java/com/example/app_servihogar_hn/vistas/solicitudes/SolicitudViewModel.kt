package com.example.app_servihogar_hn.vistas.solicitudes

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import androidx.lifecycle.SavedStateHandle
import com.example.app_servihogar_hn.datos.model.CategoriaDto
import com.example.app_servihogar_hn.datos.model.SolicitudListado
import com.example.app_servihogar_hn.datos.repository.SolicitudRepository
import com.example.app_servihogar_hn.vistas.comun.BaseViewModel
import com.example.app_servihogar_hn.vistas.comun.Evento
import com.example.app_servihogar_hn.utilidades.CacheLocal
import com.google.gson.reflect.TypeToken
import okhttp3.MultipartBody

/**
 * ViewModel del listado de solicitudes, la busqueda de cercanas y la creacion de solicitudes.
 *
 * Lo que la persona va llenando al crear una solicitud (rutas de las fotos, ubicacion, categoria)
 * se guarda en [estado] (SavedStateHandle): asi no se pierde al girar el telefono ni cuando
 * Android cierra la app en segundo plano mientras la camara esta abierta.
 */
class SolicitudViewModel(private val estado: SavedStateHandle) : BaseViewModel() {

    private val repo = SolicitudRepository()

    private val _lista = MutableLiveData<List<SolicitudListado>>()
    val lista: LiveData<List<SolicitudListado>> = _lista

    private val _categorias = MutableLiveData<List<CategoriaDto>>()
    val categorias: LiveData<List<CategoriaDto>> = _categorias

    private val _creada = MutableLiveData<Evento<Int>>()
    val creada: LiveData<Evento<Int>> = _creada

    private val authRepo = com.example.app_servihogar_hn.datos.repository.AuthRepository()

    /** Tecnico: ofertas que envio, con su resultado. */
    private val _ofertasEnviadas = MutableLiveData<List<com.example.app_servihogar_hn.datos.model.OfertaEnviadaDto>>()
    val ofertasEnviadas: LiveData<List<com.example.app_servihogar_hn.datos.model.OfertaEnviadaDto>> = _ofertasEnviadas

    fun cargarOfertasEnviadas(silencioso: Boolean = false) {
        if (_ofertasEnviadas.value == null) CacheLocal.leer<List<com.example.app_servihogar_hn.datos.model.OfertaEnviadaDto>>("ofertas",
            object : TypeToken<List<com.example.app_servihogar_hn.datos.model.OfertaEnviadaDto>>() {}.type)?.let { _ofertasEnviadas.value = it }
        ejecutar({ authRepo.ofertasEnviadas() }, silencioso = silencioso) {
            CacheLocal.guardar("ofertas", it)
            if (it != _ofertasEnviadas.value) _ofertasEnviadas.value = it
        }
    }

    // ---------------- Borrador de la nueva solicitud ----------------

    /** Rutas (en la cache de la app) de las fotos ya preparadas, en orden. */
    val fotos: LiveData<List<String>> = estado.getLiveData<List<String>>("fotos", ArrayList())

    fun agregarFoto(ruta: String) {
        val actuales = fotos.value.orEmpty()
        if (actuales.size < MAX_FOTOS) estado["fotos"] = ArrayList(actuales + ruta)
    }

    fun quitarFoto(ruta: String) {
        estado["fotos"] = ArrayList(fotos.value.orEmpty() - ruta)
        java.io.File(ruta).delete()
    }

    /** Foto que la camara esta tomando en este momento (se recupera al volver de la camara). */
    var fotoPendiente: String?
        get() = estado["fotoPendiente"]
        set(valor) { estado["fotoPendiente"] = valor }

    var latitud: Double?
        get() = estado["latitud"]
        set(valor) { estado["latitud"] = valor }

    var longitud: Double?
        get() = estado["longitud"]
        set(valor) { estado["longitud"] = valor }

    var textoUbicacion: String?
        get() = estado["textoUbicacion"]
        set(valor) { estado["textoUbicacion"] = valor }

    var categoriaElegida: String?
        get() = estado["categoria"]
        set(valor) { estado["categoria"] = valor }

    // ---------------- Listado ----------------

    /** Muestra al instante la ultima lista guardada en el telefono y luego la actualiza con el servidor. */
    fun cargarLista(silencioso: Boolean = false) {
        if (_lista.value == null) CacheLocal.leer<List<SolicitudListado>>("lista",
            object : TypeToken<List<SolicitudListado>>() {}.type)?.let { _lista.value = it }
        ejecutar({ repo.listar() }, silencioso = silencioso) {
            CacheLocal.guardar("lista", it)
            if (it != _lista.value) _lista.value = it
        }
    }

    /** Tecnico: solicitudes pendientes dentro del radio, ordenadas por distancia. */
    fun cargarCercanas(lat: Double, lng: Double, radioKm: Double) =
        ejecutar({ repo.cercanas(lat, lng, radioKm) }) {
            _lista.value = it
            if (it.isEmpty()) avisar("No hay solicitudes pendientes a ${radioKm.toInt()} km")
        }

    fun cancelar(solicitudId: Int, motivo: String) = ejecutar({ repo.cancelar(solicitudId, motivo) }) {
        avisar("Solicitud cancelada")
        cargarLista()
    }

    fun cargarCategorias() = ejecutar({ repo.listarCategorias() }) { _categorias.value = it }

    fun crearSolicitud(categoria: String, descripcion: String, fotos: List<MultipartBody.Part>, lat: Double?, lng: Double?) {
        when {
            descripcion.isBlank() -> return avisar("Escribe una descripción del problema")
            descripcion.length > 500 -> return avisar("La descripción puede tener máximo 500 caracteres")
            fotos.size > MAX_FOTOS -> return avisar("Puedes adjuntar máximo $MAX_FOTOS fotos")
        }
        ejecutar({ repo.crear(categoria, descripcion.trim(), fotos, lat, lng) }) {
            avisar("Solicitud creada. Te avisaremos cuando lleguen ofertas.")
            this.fotos.value.orEmpty().forEach { java.io.File(it).delete() }
            estado["fotos"] = ArrayList<String>()
            _creada.value = Evento(it.id)
        }
    }

    companion object {
        const val MAX_FOTOS = 5
    }
}
