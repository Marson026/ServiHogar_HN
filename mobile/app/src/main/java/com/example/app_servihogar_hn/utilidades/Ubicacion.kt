package com.example.app_servihogar_hn.utilidades

import android.app.Activity
import android.content.Context
import android.content.Intent
import android.location.Address
import android.location.Geocoder
import android.net.Uri
import android.os.Build
import android.provider.Settings
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.withContext
import java.util.Locale
import kotlin.coroutines.resume

/** Ayudas de ubicacion y permisos para que la persona vea textos claros en lugar de coordenadas. */
object Ubicacion {

    /**
     * Convierte coordenadas en una direccion corta ("Col. Kennedy, Tegucigalpa").
     * Si no hay internet o el telefono no tiene geocodificador, devuelve null.
     */
    suspend fun direccion(context: Context, lat: Double, lng: Double): String? {
        if (!Geocoder.isPresent()) return null
        val geocoder = Geocoder(context, Locale.Builder().setLanguage("es").setRegion("HN").build())
        val resultado: Address? = try {
            if (Build.VERSION.SDK_INT >= 33) {
                suspendCancellableCoroutine { cont ->
                    geocoder.getFromLocation(lat, lng, 1, object : Geocoder.GeocodeListener {
                        override fun onGeocode(lista: MutableList<Address>) { cont.resume(lista.firstOrNull()) }
                        override fun onError(mensaje: String?) { cont.resume(null) }
                    })
                }
            } else {
                withContext(Dispatchers.IO) {
                    @Suppress("DEPRECATION")
                    geocoder.getFromLocation(lat, lng, 1)?.firstOrNull()
                }
            }
        } catch (e: Exception) {
            null
        }
        return resultado?.let { a ->
            listOfNotNull(a.subLocality ?: a.thoroughfare, a.locality ?: a.subAdminArea, a.adminArea)
                .distinct()
                .joinToString(", ")
                .ifBlank { null }
        }
    }

    /** Abre el mapa del telefono en esas coordenadas. */
    fun abrirMapa(context: Context, lat: Double, lng: Double) {
        context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("geo:$lat,$lng?q=$lat,$lng(Servicio)")))
    }

    /**
     * true si Android ya no mostrara el cuadro de permiso (la persona marco "No volver a preguntar"):
     * en ese caso la unica salida es abrir los Ajustes de la app.
     */
    fun permisoBloqueado(activity: Activity, permiso: String): Boolean =
        !activity.shouldShowRequestPermissionRationale(permiso)

    fun abrirAjustesDeLaApp(context: Context) {
        context.startActivity(
            Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.packageName, null))
        )
    }
}
