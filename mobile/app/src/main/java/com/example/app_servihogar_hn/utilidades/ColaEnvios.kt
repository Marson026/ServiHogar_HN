package com.example.app_servihogar_hn.utilidades

import android.Manifest
import android.content.Context
import android.content.pm.PackageManager
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import androidx.work.BackoffPolicy
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.ActualizarPerfilRequest
import com.example.app_servihogar_hn.datos.repository.AuthRepository
import com.example.app_servihogar_hn.datos.repository.Resultado
import com.example.app_servihogar_hn.datos.repository.SolicitudRepository
import com.google.gson.Gson
import com.google.gson.reflect.TypeToken
import java.io.File
import java.util.concurrent.TimeUnit

/**
 * Cola de envios sin internet ("outbox").
 *
 * Si la persona envia algo sin conexion (mensaje, calificacion, oferta o datos del perfil),
 * se guarda aqui y WorkManager lo envia solo cuando vuelve el internet,
 * aunque la app este cerrada. Se respeta el orden en que se hizo cada accion.
 *
 * Si el servidor lo rechaza al enviarlo (por ejemplo, la solicitud ya tiene tecnico),
 * se descarta y se avisa con una notificacion.
 */
object ColaEnvios {

    enum class Tipo { MENSAJE, RESENA, OFERTA, PERFIL }

    data class Pendiente(
        val id: Long,
        val usuarioId: Int,
        val tipo: Tipo,
        val solicitudId: Int = 0,
        val texto: String? = null,
        val numero: Double? = null,
        val perfil: ActualizarPerfilRequest? = null,
        val fecha: String
    )

    private val gson = Gson()
    private val bloqueo = Any()
    private val tipoLista = object : TypeToken<List<Pendiente>>() {}.type
    private fun archivo() = File(AppContext.context.filesDir, "cola_envios.json")

    fun todos(): List<Pendiente> = synchronized(bloqueo) {
        try { archivo().takeIf { it.exists() }?.let { gson.fromJson<List<Pendiente>>(it.readText(), tipoLista) } ?: emptyList() }
        catch (_: Exception) { emptyList() }
    }

    private fun escribir(lista: List<Pendiente>) = synchronized(bloqueo) { archivo().writeText(gson.toJson(lista)) }

    /** Pendientes del usuario con sesion iniciada (otra cuenta en el mismo telefono no los ve). */
    fun delUsuario() = todos().filter { it.usuarioId == TokenManager.usuarioId }

    fun mensajesPendientes(solicitudId: Int) =
        delUsuario().filter { it.tipo == Tipo.MENSAJE && it.solicitudId == solicitudId }

    fun agregar(tipo: Tipo, solicitudId: Int = 0, texto: String? = null, numero: Double? = null, perfil: ActualizarPerfilRequest? = null) {
        val fecha = java.text.SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss", java.util.Locale.US)
            .apply { timeZone = java.util.TimeZone.getTimeZone("UTC") }.format(java.util.Date())
        synchronized(bloqueo) {
            var lista = todos()
            // Del perfil solo importa el ultimo guardado.
            if (tipo == Tipo.PERFIL) lista = lista.filterNot { it.tipo == Tipo.PERFIL && it.usuarioId == TokenManager.usuarioId }
            escribir(lista + Pendiente(System.nanoTime(), TokenManager.usuarioId, tipo, solicitudId, texto, numero, perfil, fecha))
        }
        programar(AppContext.context)
    }

    fun quitar(id: Long) = synchronized(bloqueo) { escribir(todos().filterNot { it.id == id }) }

    /** Al cerrar sesion: se descarta lo pendiente de esa cuenta (no debe enviarse con otra sesion). */
    fun borrarDelUsuario(usuarioId: Int) = synchronized(bloqueo) { escribir(todos().filterNot { it.usuarioId == usuarioId }) }

    /** Pide a Android que ejecute el envio en cuanto haya internet. */
    fun programar(context: Context) {
        if (todos().isEmpty()) return
        val tarea = OneTimeWorkRequestBuilder<EnviarPendientesWorker>()
            .setConstraints(Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
            .setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 30, TimeUnit.SECONDS)
            .build()
        WorkManager.getInstance(context).enqueueUniqueWork("cola_envios", ExistingWorkPolicy.APPEND_OR_REPLACE, tarea)
    }

    /** Envia un pendiente. Devuelve null si salio bien, o el Error del servidor. */
    suspend fun enviar(p: Pendiente): Resultado.Error? {
        val repo = SolicitudRepository()
        val r: Resultado<*> = when (p.tipo) {
            Tipo.MENSAJE -> repo.enviarMensaje(p.solicitudId, p.texto.orEmpty())
            Tipo.RESENA -> repo.crearResena(p.solicitudId, (p.numero ?: 0.0).toInt(), p.texto.orEmpty())
            Tipo.OFERTA -> repo.crearOferta(p.solicitudId, p.numero ?: 0.0, p.texto.orEmpty())
            Tipo.PERFIL -> AuthRepository().actualizarPerfil(p.perfil ?: return null)
        }
        return r as? Resultado.Error
    }

    fun descripcion(p: Pendiente) = when (p.tipo) {
        Tipo.MENSAJE -> "tu mensaje \"${p.texto.orEmpty().take(40)}\""
        Tipo.RESENA -> "tu calificación"
        Tipo.OFERTA -> "tu oferta de L ${"%.2f".format(p.numero ?: 0.0)}"
        Tipo.PERFIL -> "los cambios de tu perfil"
    }

    /** Se reintenta si no hay conexion o el servidor fallo temporalmente; se descarta si lo rechazo. */
    fun esTemporal(e: Resultado.Error) = e.sinConexion || e.estadoHttp == 401 || e.estadoHttp == 408 || e.estadoHttp == 429 || e.estadoHttp >= 500

    fun notificarRechazo(context: Context, p: Pendiente, motivo: String) {
        if (ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED &&
            android.os.Build.VERSION.SDK_INT >= 33) return
        val n = NotificationCompat.Builder(context, Notificaciones.CANAL)
            .setSmallIcon(R.drawable.ic_logo)
            .setContentTitle("No se pudo enviar ${descripcion(p)}")
            .setContentText(motivo)
            .setStyle(NotificationCompat.BigTextStyle().bigText(motivo))
            .setAutoCancel(true)
            .build()
        try { NotificationManagerCompat.from(context).notify(p.id.toInt(), n) } catch (_: SecurityException) { }
    }
}

/** Trabajo en segundo plano que vacia la cola cuando hay internet. */
class EnviarPendientesWorker(context: Context, params: WorkerParameters) : CoroutineWorker(context, params) {
    override suspend fun doWork(): Result {
        // Se lee la cola en cada vuelta: si llegan nuevos mientras se envia, tambien salen.
        while (true) {
            val p = ColaEnvios.todos().firstOrNull() ?: return Result.success()
            if (p.usuarioId != TokenManager.usuarioId || !TokenManager.estaAutenticado()) {
                // Pertenece a otra sesion: no se puede enviar con la cuenta actual.
                ColaEnvios.borrarDelUsuario(p.usuarioId)
                continue
            }
            val error = ColaEnvios.enviar(p)
            when {
                error == null -> Unit
                ColaEnvios.esTemporal(error) -> return Result.retry()
                else -> ColaEnvios.notificarRechazo(applicationContext, p, error.mensaje)
            }
            ColaEnvios.quitar(p.id)
            EventosApp.avisarCambio(p.solicitudId.takeIf { it != 0 })
        }
    }
}
