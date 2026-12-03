package com.example.app_servihogar_hn.utilidades

import com.google.gson.Gson
import java.io.File
import java.lang.reflect.Type

/**
 * Copia local de lo ultimo que se vio (lista, detalle, chat, ofertas enviadas).
 * Al abrir una pantalla se muestra al instante lo guardado y luego se actualiza con el servidor,
 * asi la app no se siente lenta aunque el internet lo sea.
 *
 * Se guarda en el almacenamiento PRIVADO de la app (ninguna otra app lo puede leer),
 * separado por usuario, y se borra completo al cerrar sesion.
 */
object CacheLocal {
    private val gson = Gson()

    private fun carpeta(): File = File(AppContext.context.filesDir, "cache_datos").apply { mkdirs() }
    private fun archivo(clave: String) = File(carpeta(), "${TokenManager.usuarioId}_$clave.json")

    fun guardar(clave: String, valor: Any) {
        try { archivo(clave).writeText(gson.toJson(valor)) } catch (_: Exception) { }
    }

    fun <T> leer(clave: String, tipo: Type): T? = try {
        val f = archivo(clave)
        if (f.exists()) gson.fromJson<T>(f.readText(), tipo) else null
    } catch (_: Exception) { null }

    fun borrarTodo() {
        try { carpeta().deleteRecursively() } catch (_: Exception) { }
    }
}
