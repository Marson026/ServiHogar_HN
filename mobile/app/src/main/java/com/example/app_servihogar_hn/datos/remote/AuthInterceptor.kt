package com.example.app_servihogar_hn.datos.remote

import android.content.Intent
import com.example.app_servihogar_hn.datos.model.RefreshRequest
import com.example.app_servihogar_hn.utilidades.AppContext
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.vistas.autenticacion.LoginActivity
import okhttp3.Authenticator
import okhttp3.Interceptor
import okhttp3.Request
import okhttp3.Response
import okhttp3.Route

/**
 * Interceptor: agrega "Authorization: Bearer <accessToken>" a cada peticion
 * (excepto login/registro/refresh, que no lo necesitan).
 */
class AuthInterceptor : Interceptor {
    override fun intercept(chain: Interceptor.Chain): Response {
        val original = chain.request()
        val token = TokenManager.token
        if (token.isNullOrBlank() || esRutaPublica(original)) {
            return chain.proceed(original)
        }
        return chain.proceed(original.newBuilder().header("Authorization", "Bearer $token").build())
    }
}

/**
 * Authenticator: OkHttp lo llama automaticamente cuando la API responde 401.
 * Usa el refresh token para pedir un access token nuevo y repite la peticion original.
 * Si el refresh tambien falla, cierra la sesion y lleva al Login.
 */
class TokenAuthenticator : Authenticator {

    override fun authenticate(route: Route?, response: Response): Request? {
        val peticion = response.request
        if (esRutaPublica(peticion)) return null           // credenciales incorrectas en login: no reintentar
        if (response.priorResponse != null) return null    // ya se intento una vez: evitar ciclo infinito

        synchronized(this) {
            val tokenUsado = peticion.header("Authorization")?.removePrefix("Bearer ")
            val tokenActual = TokenManager.token

            // Otro hilo ya renovo el token mientras esperabamos: solo reintentar con el nuevo.
            if (!tokenActual.isNullOrBlank() && tokenActual != tokenUsado) {
                return peticion.newBuilder().header("Authorization", "Bearer $tokenActual").build()
            }

            val refresh = TokenManager.refreshToken ?: return cerrarSesion()
            val respuesta = try {
                RetrofitClient.apiSinAutenticacion().refrescarSync(RefreshRequest(refresh)).execute()
            } catch (e: Exception) {
                return null // sin red: no cerrar sesion, solo fallar esta peticion
            }

            val cuerpo = respuesta.body()
            if (!respuesta.isSuccessful || cuerpo == null) return cerrarSesion()

            TokenManager.guardar(cuerpo)
            return peticion.newBuilder().header("Authorization", "Bearer ${cuerpo.accessToken}").build()
        }
    }

    private fun cerrarSesion(): Request? {
        TokenManager.limpiar()
        val intent = Intent(AppContext.context, LoginActivity::class.java).apply {
            flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
            putExtra(LoginActivity.EXTRA_SESION_EXPIRADA, true)
        }
        AppContext.context.startActivity(intent)
        return null
    }
}

private val RUTAS_PUBLICAS = listOf(
    "/api/auth/login", "/api/auth/register", "/api/auth/refresh", "/api/auth/google",
    "/api/auth/verify-email", "/api/auth/resend-code", "/api/auth/forgot-password", "/api/auth/reset-password"
)

private fun esRutaPublica(request: Request) = RUTAS_PUBLICAS.any { request.url.encodedPath.endsWith(it) }
