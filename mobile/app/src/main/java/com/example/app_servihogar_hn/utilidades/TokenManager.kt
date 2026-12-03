package com.example.app_servihogar_hn.utilidades

import android.content.Context
import android.content.SharedPreferences
import androidx.security.crypto.EncryptedSharedPreferences
import androidx.security.crypto.MasterKey
import com.example.app_servihogar_hn.datos.model.AuthResponse
import com.example.app_servihogar_hn.datos.model.UsuarioDto

/**
 * Guarda la sesion de forma CIFRADA con EncryptedSharedPreferences:
 *  - La llave maestra (AES-256-GCM) vive en el Android Keystore, no en el telefono en texto plano.
 *  - Los valores (access token, refresh token, rol...) se guardan cifrados.
 * Antes los tokens estaban solo en memoria y se perdian al cerrar la app.
 */
object TokenManager {

    private const val ARCHIVO = "sesion_servihogar"
    private lateinit var prefs: SharedPreferences

    fun inicializar(context: Context) {
        val llave = MasterKey.Builder(context)
            .setKeyScheme(MasterKey.KeyScheme.AES256_GCM)
            .build()

        prefs = EncryptedSharedPreferences.create(
            context,
            ARCHIVO,
            llave,
            EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
            EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM
        )
    }

    val token: String? get() = prefs.getString("accessToken", null)
    val refreshToken: String? get() = prefs.getString("refreshToken", null)
    val rol: String? get() = prefs.getString("rol", null)
    val nombre: String? get() = prefs.getString("nombre", null)
    val usuarioId: Int get() = prefs.getInt("usuarioId", 0)
    val estadoVerificacion: String? get() = prefs.getString("estadoVerificacion", null)
    val documentosCompletos: Boolean get() = prefs.getBoolean("documentosCompletos", false)
    val motivoRechazo: String? get() = prefs.getString("motivoRechazo", null)
    val tienePassword: Boolean get() = prefs.getBoolean("tienePassword", true)
    val avatar: String? get() = prefs.getString("avatar", null)
    val fotoPerfilId: Int? get() = prefs.getInt("fotoPerfilId", 0).takeIf { it > 0 }
    val disponible: Boolean get() = prefs.getBoolean("disponible", true)

    /** Token FCM del telefono (para avisar a la API en el logout). */
    var tokenDispositivo: String?
        get() = prefs.getString("tokenDispositivo", null)
        set(valor) = prefs.edit().putString("tokenDispositivo", valor).apply()

    fun guardar(respuesta: AuthResponse) {
        prefs.edit()
            .putString("accessToken", respuesta.accessToken)
            .putString("refreshToken", respuesta.refreshToken)
            .apply()
        actualizarUsuario(respuesta.usuario)
    }

    fun actualizarUsuario(usuario: UsuarioDto) {
        prefs.edit()
            .putInt("usuarioId", usuario.id)
            .putString("rol", usuario.rol)
            .putString("nombre", usuario.nombre)
            .putString("estadoVerificacion", usuario.estadoVerificacion)
            .putString("motivoRechazo", usuario.motivoRechazo)
            .putBoolean("documentosCompletos", usuario.documentosCompletos)
            .putBoolean("tienePassword", usuario.tienePassword)
            .putString("avatar", usuario.avatar)
            .putInt("fotoPerfilId", usuario.fotoPerfilId ?: 0)
            .putBoolean("disponible", usuario.disponible)
            .apply()
    }

    fun limpiar() {
        val dispositivo = tokenDispositivo
        CacheLocal.borrarTodo()
        ColaEnvios.borrarDelUsuario(usuarioId)
        prefs.edit().clear().apply()
        tokenDispositivo = dispositivo // el token del telefono no depende de la sesion
    }

    fun estaAutenticado(): Boolean = !refreshToken.isNullOrBlank()

    fun esTecnicoAprobado(): Boolean = rol == "Tecnico" && estadoVerificacion == "Aprobado"
}
