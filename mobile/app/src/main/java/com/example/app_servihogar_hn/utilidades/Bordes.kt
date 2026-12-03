package com.example.app_servihogar_hn.utilidades

import android.app.Activity
import android.app.Application
import android.content.res.Configuration
import android.os.Build
import android.os.Bundle
import android.view.View
import android.view.ViewGroup
import androidx.core.view.ViewCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import com.example.app_servihogar_hn.R

/**
 * Pantalla completa ("edge-to-edge"), obligatoria desde Android 15:
 *  - El encabezado azul (R.id.barra) se extiende debajo de la barra de estado.
 *  - El contenido no queda debajo de la barra de navegacion ni del teclado.
 *  - Los iconos de la barra de estado se ven claros u oscuros segun el modo.
 * Se aplica a TODAS las pantallas desde App (no hay que repetirlo en cada Activity).
 */
object Bordes : Application.ActivityLifecycleCallbacks {

    override fun onActivityStarted(activity: Activity) {
        val contenido = activity.findViewById<ViewGroup>(android.R.id.content) ?: return
        val raiz = contenido.getChildAt(0) ?: return
        if (raiz.getTag(R.id.barra) == true) return // ya aplicado
        raiz.setTag(R.id.barra, true)

        WindowCompat.setDecorFitsSystemWindows(activity.window, false)
        val oscuro = (activity.resources.configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK) == Configuration.UI_MODE_NIGHT_YES
        WindowCompat.getInsetsController(activity.window, activity.window.decorView).apply {
            isAppearanceLightStatusBars = false        // encabezado oscuro en ambos modos: iconos claros
            isAppearanceLightNavigationBars = !oscuro
        }
        if (Build.VERSION.SDK_INT >= 29) activity.window.isNavigationBarContrastEnforced = false

        val barra = raiz.findViewById<View>(R.id.barra)
        val izq = raiz.paddingLeft; val der = raiz.paddingRight; val arriba = raiz.paddingTop; val abajo = raiz.paddingBottom
        val barraArriba = barra?.paddingTop ?: 0

        ViewCompat.setOnApplyWindowInsetsListener(raiz) { v, insets ->
            val sistema = insets.getInsets(WindowInsetsCompat.Type.systemBars() or WindowInsetsCompat.Type.displayCutout())
            val teclado = insets.getInsets(WindowInsetsCompat.Type.ime())
            if (barra != null) {
                barra.setPadding(barra.paddingLeft, barraArriba + sistema.top, barra.paddingRight, barra.paddingBottom)
                v.setPadding(izq + sistema.left, arriba, der + sistema.right, abajo + maxOf(sistema.bottom, teclado.bottom))
            } else {
                v.setPadding(izq + sistema.left, arriba + sistema.top, der + sistema.right, abajo + maxOf(sistema.bottom, teclado.bottom))
            }
            insets
        }
        ViewCompat.requestApplyInsets(raiz)
    }

    override fun onActivityCreated(activity: Activity, savedInstanceState: Bundle?) = Unit
    override fun onActivityResumed(activity: Activity) = Unit
    override fun onActivityPaused(activity: Activity) = Unit
    override fun onActivityStopped(activity: Activity) = Unit
    override fun onActivitySaveInstanceState(activity: Activity, outState: Bundle) = Unit
    override fun onActivityDestroyed(activity: Activity) = Unit
}
