package com.example.app_servihogar_hn.datos.repository

import com.example.app_servihogar_hn.datos.model.*
import com.example.app_servihogar_hn.datos.remote.RetrofitClient
import com.example.app_servihogar_hn.utilidades.ApiErrorParser
import com.example.app_servihogar_hn.utilidades.TokenManager
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.MultipartBody
import retrofit2.Response

/** Resultado de una operacion: Ok con el valor, o Error con mensaje y codigo de la API. */
sealed class Resultado<out T> {
    data class Ok<T>(val valor: T) : Resultado<T>()
    data class Error(val mensaje: String, val codigo: String? = null, val estadoHttp: Int = 0, val sinConexion: Boolean = false) : Resultado<Nothing>()
}

/**
 * Ejecuta una llamada a la API en un hilo de fondo y la convierte en Resultado.
 * Elimina el try/catch repetido que antes habia en cada metodo de los repositorios.
 */
suspend fun <T, R> llamar(peticion: suspend () -> Response<T>, transformar: (T?) -> R): Resultado<R> =
    withContext(Dispatchers.IO) {
        try {
            val respuesta = peticion()
            if (respuesta.isSuccessful) {
                Resultado.Ok(transformar(respuesta.body()))
            } else {
                val error = ApiErrorParser.interpretar(respuesta)
                Resultado.Error(error.mensaje, error.codigo, error.estadoHttp)
            }
        } catch (e: Exception) {
            Resultado.Error("No hay conexión con el servidor. Revisa tu internet.", sinConexion = e is java.io.IOException)
        }
    }

/** Variante para respuestas que siempre traen cuerpo. */
suspend fun <T> llamar(peticion: suspend () -> Response<T>): Resultado<T> =
    when (val r = llamar(peticion) { it }) {
        is Resultado.Ok -> r.valor?.let { Resultado.Ok(it) } ?: Resultado.Error("Respuesta vacia del servidor")
        is Resultado.Error -> r
    }

class AuthRepository {
    private val api = RetrofitClient.api()

    suspend fun login(correo: String, password: String): Resultado<AuthResponse> =
        llamar { api.login(LoginRequest(correo, password)) }.also { guardarSiOk(it) }

    suspend fun loginGoogle(idToken: String, rol: String?): Resultado<AuthResponse> =
        llamar { api.loginGoogle(GoogleLoginRequest(idToken, rol)) }.also { guardarSiOk(it) }

    suspend fun registro(nombre: String, correo: String, password: String, rol: String): Resultado<String> =
        llamar({ api.registro(RegistroRequest(nombre, correo, password, rol)) }) { it?.mensaje ?: "Registro exitoso" }

    suspend fun verificarCorreo(correo: String, codigo: String): Resultado<String> =
        llamar({ api.verificarCorreo(VerificarCorreoRequest(correo, codigo)) }) { it?.mensaje ?: "Correo verificado" }

    suspend fun reenviarCodigo(correo: String): Resultado<String> =
        llamar({ api.reenviarCodigo(CorreoRequest(correo)) }) { it?.mensaje ?: "Código enviado" }

    suspend fun olvidePassword(correo: String): Resultado<String> =
        llamar({ api.olvidePassword(CorreoRequest(correo)) }) { it?.mensaje ?: "Revisa tu correo" }

    suspend fun restablecerPassword(correo: String, clave: String, nueva: String): Resultado<String> =
        llamar({ api.restablecerPassword(RestablecerPasswordRequest(correo, clave, nueva)) }) { it?.mensaje ?: "Contraseña actualizada" }

    suspend fun perfil(): Resultado<UsuarioDto> =
        llamar { api.perfil() }.also { if (it is Resultado.Ok) TokenManager.actualizarUsuario(it.valor) }

    /** Revoca el refresh token en el servidor y borra la sesion local (aunque no haya red). */
    suspend fun logout() {
        val refresh = TokenManager.refreshToken
        if (refresh != null) {
            llamar({ api.logout(LogoutRequest(refresh, TokenManager.tokenDispositivo)) }) { }
        }
        TokenManager.limpiar()
    }

    /** Elimina la cuenta en el servidor y, si funciona, borra la sesion local. */
    suspend fun eliminarCuenta(password: String?): Resultado<Unit> =
        llamar({ api.eliminarCuenta(EliminarCuentaRequest(password)) }) { }
            .also { if (it is Resultado.Ok) TokenManager.limpiar() }

    suspend fun subirDocumentos(dni: MultipartBody.Part?, constancia: MultipartBody.Part?): Resultado<UsuarioDto> =
        llamar { api.subirDocumentos(dni, constancia) }.also { if (it is Resultado.Ok) TokenManager.actualizarUsuario(it.valor) }

    // ---------------- Perfil ----------------
    private fun guardarUsuario(r: Resultado<UsuarioDto>) {
        if (r is Resultado.Ok) TokenManager.actualizarUsuario(r.valor)
    }

    suspend fun actualizarPerfil(datos: ActualizarPerfilRequest): Resultado<UsuarioDto> =
        llamar { api.actualizarPerfil(datos) }.also { guardarUsuario(it) }

    suspend fun subirFotoPerfil(foto: MultipartBody.Part): Resultado<UsuarioDto> =
        llamar { api.subirFotoPerfil(foto) }.also { guardarUsuario(it) }

    suspend fun eliminarFotoPerfil(): Resultado<UsuarioDto> =
        llamar { api.eliminarFotoPerfil() }.also { guardarUsuario(it) }

    suspend fun cambiarPassword(actual: String?, nueva: String): Resultado<String> =
        llamar({ api.cambiarPassword(CambiarPasswordRequest(actual, nueva)) }) { it?.mensaje ?: "Contraseña actualizada" }

    suspend fun perfilTecnico(id: Int): Resultado<PerfilTecnicoDto> = llamar { api.perfilTecnico(id) }

    suspend fun resumenTecnico(): Resultado<ResumenTecnicoDto> = llamar { api.resumenTecnico() }

    suspend fun ofertasEnviadas(): Resultado<List<OfertaEnviadaDto>> =
        llamar({ api.ofertasEnviadas() }) { it?.items ?: emptyList() }

    // ---------------- Administrador ----------------
    suspend fun obtenerTecnicos(): Resultado<List<TecnicoAdminDto>> =
        llamar({ api.obtenerTecnicos() }) { it?.items ?: emptyList() }

    suspend fun verificarTecnico(id: Int, estado: String, motivo: String?): Resultado<Unit> =
        llamar({ api.verificarTecnico(id, VerificarTecnicoRequest(estado, motivo)) }) { }

    private fun guardarSiOk(r: Resultado<AuthResponse>) {
        if (r is Resultado.Ok) TokenManager.guardar(r.valor)
    }
}
