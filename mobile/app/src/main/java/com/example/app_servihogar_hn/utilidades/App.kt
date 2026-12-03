package com.example.app_servihogar_hn.utilidades

import android.app.Application
import android.app.NotificationChannel
import android.app.NotificationManager
import android.os.Build
import com.example.app_servihogar_hn.BuildConfig
import com.google.firebase.FirebaseApp
import com.google.firebase.FirebaseOptions

class App : Application() {
    override fun onCreate() {
        super.onCreate()
        AppContext.context = this
        TokenManager.inicializar(this)
        registerActivityLifecycleCallbacks(Bordes) // pantalla completa con margenes correctos en todas las pantallas
        crearCanalNotificaciones()
        inicializarFirebase()
        ColaEnvios.programar(this) // si quedo algo sin enviar, sale en cuanto haya internet
    }

    /** Android 8+ exige un canal para mostrar notificaciones. */
    private fun crearCanalNotificaciones() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val canal = NotificationChannel(
                Notificaciones.CANAL, "Avisos de ServiHogar", NotificationManager.IMPORTANCE_HIGH
            ).apply { description = "Ofertas, cambios de estado del servicio y mensajes del chat" }
            getSystemService(NotificationManager::class.java).createNotificationChannel(canal)
        }
    }

    /**
     * Firebase se inicializa con los datos de local.properties (firebase.appId, firebase.apiKey...).
     * Si no estan configurados, la app funciona igual pero sin notificaciones push.
     */
    private fun inicializarFirebase() {
        if (BuildConfig.FIREBASE_APP_ID.isBlank() || FirebaseApp.getApps(this).isNotEmpty()) return
        val opciones = FirebaseOptions.Builder()
            .setApplicationId(BuildConfig.FIREBASE_APP_ID)
            .setApiKey(BuildConfig.FIREBASE_API_KEY)
            .setProjectId(BuildConfig.FIREBASE_PROJECT_ID)
            .setGcmSenderId(BuildConfig.FIREBASE_SENDER_ID)
            .build()
        FirebaseApp.initializeApp(this, opciones)
    }
}
