package com.example.app_servihogar_hn.utilidades

import android.Manifest
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.DispositivoRequest
import com.example.app_servihogar_hn.datos.remote.RetrofitClient
import com.example.app_servihogar_hn.vistas.detalle.DetalleSolicitudActivity
import com.example.app_servihogar_hn.vistas.solicitudes.ListaSolicitudesActivity
import com.google.firebase.FirebaseApp
import com.google.firebase.messaging.FirebaseMessaging
import com.google.firebase.messaging.FirebaseMessagingService
import com.google.firebase.messaging.RemoteMessage
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.tasks.await

object Notificaciones {
    const val CANAL = "servihogar_avisos"

    fun firebaseDisponible(context: Context) = FirebaseApp.getApps(context).isNotEmpty()

    /** Obtiene el token FCM del telefono y lo registra en la API (POST /api/dispositivos). */
    fun registrarDispositivo(context: Context) {
        if (!firebaseDisponible(context) || !TokenManager.estaAutenticado()) return
        CoroutineScope(Dispatchers.IO).launch {
            try {
                val token = FirebaseMessaging.getInstance().token.await()
                enviarTokenAlServidor(token)
            } catch (_: Exception) {
                // Sin red o sin Google Play Services: se intenta en el siguiente inicio de sesion.
            }
        }
    }

    suspend fun enviarTokenAlServidor(token: String) {
        TokenManager.tokenDispositivo = token
        if (TokenManager.estaAutenticado()) {
            RetrofitClient.api().registrarDispositivo(DispositivoRequest(token))
        }
    }

    /** Muestra la notificacion. Al tocarla abre el detalle de la solicitud (si viene el id). */
    fun mostrar(context: Context, titulo: String, mensaje: String, solicitudId: Int?) {
        if (ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED &&
            android.os.Build.VERSION.SDK_INT >= 33) return

        val intent = if (solicitudId != null) {
            Intent(context, DetalleSolicitudActivity::class.java).putExtra("solicitudId", solicitudId)
        } else {
            Intent(context, ListaSolicitudesActivity::class.java)
        }.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP)

        val pending = PendingIntent.getActivity(
            context, solicitudId ?: 0, intent, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        )

        val notificacion = NotificationCompat.Builder(context, CANAL)
            .setSmallIcon(R.mipmap.ic_launcher)
            .setContentTitle(titulo)
            .setContentText(mensaje)
            .setStyle(NotificationCompat.BigTextStyle().bigText(mensaje))
            .setPriority(NotificationCompat.PRIORITY_HIGH)
            .setAutoCancel(true)
            .setContentIntent(pending)
            .build()

        NotificationManagerCompat.from(context).notify(System.currentTimeMillis().toInt(), notificacion)
    }
}

/** Servicio que recibe los mensajes de Firebase Cloud Messaging. */
class ServiHogarMessagingService : FirebaseMessagingService() {

    override fun onMessageReceived(mensaje: RemoteMessage) {
        val titulo = mensaje.notification?.title ?: mensaje.data["titulo"] ?: "ServiHogar"
        val texto = mensaje.notification?.body ?: mensaje.data["mensaje"] ?: ""
        val solicitudId = mensaje.data["solicitudId"]?.toIntOrNull()
        Notificaciones.mostrar(this, titulo, texto, solicitudId)
        EventosApp.avisarCambio(solicitudId) // las pantallas abiertas se actualizan solas
    }

    /** Firebase cambio el token del telefono: se avisa a la API. */
    override fun onNewToken(token: String) {
        CoroutineScope(Dispatchers.IO).launch {
            try { Notificaciones.enviarTokenAlServidor(token) } catch (_: Exception) { }
        }
    }
}
