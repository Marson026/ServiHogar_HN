package com.example.app_servihogar_hn.utilidades

import org.json.JSONObject
import retrofit2.Response

/** Error de la API ya interpretado: mensaje para el usuario + codigo opcional (ej. "CorreoNoVerificado"). */
data class ErrorApi(val mensaje: String, val codigo: String?, val estadoHttp: Int)

/**
 * Lee el cuerpo "problem+json" que devuelve la API:
 * { "title": "...", "status": 403, "codigo": "TecnicoNoVerificado", "errors": { "Campo": ["mensaje"] } }
 */
object ApiErrorParser {

    fun mensaje(response: Response<*>): String = interpretar(response).mensaje

    fun interpretar(response: Response<*>): ErrorApi {
        val raw = try { response.errorBody()?.string() } catch (e: Exception) { null }
        val codigoHttp = response.code()
        if (raw.isNullOrBlank()) return ErrorApi(porDefecto(codigoHttp), null, codigoHttp)

        return try {
            val json = JSONObject(raw)
            val codigo = json.optString("codigo").ifBlank { null }
            val errores = json.optJSONObject("errors")
            val mensaje = when {
                // Errores de validacion: se muestra el primer mensaje del primer campo.
                errores != null && errores.length() > 0 ->
                    errores.optJSONArray(errores.keys().next())?.optString(0) ?: json.optString("title")
                json.has("title") -> json.optString("title")
                else -> porDefecto(codigoHttp)
            }
            ErrorApi(mensaje, codigo, codigoHttp)
        } catch (e: Exception) {
            ErrorApi(porDefecto(codigoHttp), null, codigoHttp)
        }
    }

    private fun porDefecto(codigo: Int) = when (codigo) {
        401 -> "Tu sesión expiró. Inicia sesión de nuevo."
        403 -> "No tienes permiso para esta acción."
        404 -> "No se encontró la información."
        409 -> "La operación no se puede realizar en el estado actual."
        429 -> "Demasiados intentos. Espera un minuto."
        in 500..599 -> "El servidor tuvo un problema. Intenta más tarde."
        else -> "Error $codigo"
    }
}
