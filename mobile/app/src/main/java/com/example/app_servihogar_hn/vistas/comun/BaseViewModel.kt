package com.example.app_servihogar_hn.vistas.comun

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.example.app_servihogar_hn.datos.repository.Resultado
import kotlinx.coroutines.launch

/**
 * Evento que se consume una sola vez (un Toast o una navegacion). Evita que el mensaje
 * se repita al girar la pantalla, que era un problema con LiveData<String?> + limpiarMensaje().
 */
class Evento<out T>(private val contenido: T) {
    private var consumido = false
    fun consumir(): T? = if (consumido) null else { consumido = true; contenido }
    /** Lee el contenido sin marcarlo como consumido (lo pueden leer varias pantallas). */
    fun peek(): T = contenido
}

/**
 * Base de todos los ViewModels (patron MVVM):
 *  - La Activity solo dibuja y reacciona a LiveData; nunca llama a la API directamente.
 *  - El ViewModel llama al Repositorio y publica el resultado.
 */
abstract class BaseViewModel : ViewModel() {

    protected val _mensaje = MutableLiveData<Evento<String>>()
    val mensaje: LiveData<Evento<String>> = _mensaje

    protected val _cargando = MutableLiveData(false)
    val cargando: LiveData<Boolean> = _cargando

    /**
     * Ejecuta una operacion del repositorio, maneja "cargando" y los errores.
     * [silencioso] = recarga en segundo plano: no muestra el indicador de carga ni avisos de error
     * (la persona sigue viendo los datos que ya tenia mientras se actualizan).
     */
    protected fun <T> ejecutar(
        operacion: suspend () -> Resultado<T>,
        alError: (Resultado.Error) -> Unit = { _mensaje.value = Evento(it.mensaje) },
        silencioso: Boolean = false,
        alTerminar: (T) -> Unit
    ) {
        if (!silencioso) _cargando.value = true
        viewModelScope.launch {
            when (val r = operacion()) {
                is Resultado.Ok -> alTerminar(r.valor)
                is Resultado.Error -> if (!silencioso) alError(r)
            }
            if (!silencioso) _cargando.value = false
        }
    }

    protected fun avisar(texto: String) {
        _mensaje.value = Evento(texto)
    }
}
