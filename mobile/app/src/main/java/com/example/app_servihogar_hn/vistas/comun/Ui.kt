package com.example.app_servihogar_hn.vistas.comun

import android.app.Activity
import android.content.Context
import android.content.res.ColorStateList
import android.graphics.drawable.GradientDrawable
import android.view.View
import android.widget.ImageButton
import android.widget.TextView
import androidx.annotation.ColorRes
import androidx.annotation.DrawableRes
import androidx.core.content.ContextCompat
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.Estados
import com.google.android.material.snackbar.Snackbar

/**
 * Piezas visuales reutilizables del sistema de diseno ServiHogar HN.
 * Todos los colores salen de res/values(-night)/colors.xml, asi funcionan en modo claro y oscuro.
 */
object Ui {

    fun dp(context: Context, valor: Float): Int = (valor * context.resources.displayMetrics.density).toInt()

    fun color(context: Context, @ColorRes id: Int) = ContextCompat.getColor(context, id)

    // ---------------- Encabezado ----------------

    /** Configura el encabezado comun (layout/barra_superior.xml). */
    fun barra(activity: Activity, titulo: String, subtitulo: String? = null, atras: Boolean = true) {
        activity.findViewById<TextView>(R.id.tvTituloBarra)?.text = titulo
        activity.findViewById<TextView>(R.id.tvSubtituloBarra)?.apply {
            text = subtitulo
            visibility = if (subtitulo.isNullOrBlank()) View.GONE else View.VISIBLE
        }
        activity.findViewById<ImageButton>(R.id.btnAtras)?.apply {
            visibility = if (atras) View.VISIBLE else View.GONE
            setOnClickListener {
                (activity as? androidx.activity.ComponentActivity)?.onBackPressedDispatcher?.onBackPressed() ?: activity.finish()
            }
        }
    }

    // ---------------- Chips de estado ----------------

    /** Pinta un TextView como chip redondeado (fondo suave + texto del mismo tono). */
    fun chip(tv: TextView, texto: String, @ColorRes colorTexto: Int, @ColorRes colorFondo: Int) {
        val c = tv.context
        tv.text = texto
        tv.setTextColor(color(c, colorTexto))
        tv.textSize = 12f
        tv.setPadding(dp(c, 10f), dp(c, 3f), dp(c, 10f), dp(c, 3f))
        tv.background = GradientDrawable().apply {
            cornerRadius = dp(c, 12f).toFloat()
            setColor(color(c, colorFondo))
        }
    }

    /** Chip con el color que corresponde a cada estado de la solicitud. */
    fun chipEstado(tv: TextView, estado: String) {
        val (texto, fondo) = colorEstado(estado)
        chip(tv, Estados.texto(estado), texto, fondo)
    }

    fun colorEstado(estado: String): Pair<Int, Int> = when (estado) {
        Estados.PENDIENTE -> R.color.marca to R.color.marca_fondo
        Estados.ACEPTADA, Estados.EN_CAMINO, Estados.EN_PROCESO -> R.color.alerta to R.color.alerta_fondo
        Estados.FINALIZADA -> R.color.exito to R.color.exito_fondo
        Estados.CANCELADA -> R.color.error to R.color.error_fondo
        else -> R.color.texto_sec to R.color.superficie_alt
    }

    /** Fondo redondeado de un color (tarjetas de icono, burbujas, etc.). */
    fun redondear(view: View, @ColorRes fondo: Int, radioDp: Float = 14f, @ColorRes borde: Int? = null) {
        val c = view.context
        view.background = GradientDrawable().apply {
            cornerRadius = dp(c, radioDp).toFloat()
            setColor(color(c, fondo))
            if (borde != null) setStroke(dp(c, 1f), color(c, borde))
        }
    }

    fun tintar(view: ImageButton, @ColorRes id: Int) {
        view.imageTintList = ColorStateList.valueOf(color(view.context, id))
    }

    // ---------------- Categorias ----------------

    @DrawableRes
    fun iconoCategoria(nombre: String): Int {
        val n = nombre.lowercase()
        return when {
            "fontan" in n || "agua" in n -> R.drawable.ic_cat_fontaneria
            "electric" in n -> R.drawable.ic_cat_electricidad
            "aire" in n -> R.drawable.ic_cat_aire
            "carpint" in n || "mueble" in n -> R.drawable.ic_cat_carpinteria
            "linea" in n || "línea" in n || "refri" in n || "lavadora" in n -> R.drawable.ic_cat_lineablanca
            else -> R.drawable.ic_herramienta
        }
    }

    /** Nombre de categoria con tildes para mostrar (la API guarda "Fontaneria", "Linea blanca"...). */
    fun nombreCategoria(nombre: String): String = when (nombre.lowercase()) {
        "fontaneria" -> "Fontanería"
        "carpinteria" -> "Carpintería"
        "linea blanca" -> "Línea blanca"
        else -> nombre
    }

    // ---------------- Avisos ----------------

    /**
     * Aviso en la parte de abajo (Snackbar) en lugar de Toast: se lee mejor, respeta el tema
     * y permite una accion (por ejemplo "Reintentar").
     */
    fun aviso(activity: Activity, mensaje: String, accion: String? = null, alTocar: (() -> Unit)? = null) {
        val raiz = activity.findViewById<View>(android.R.id.content) ?: return
        val barra = Snackbar.make(raiz, mensaje, if (accion != null) Snackbar.LENGTH_LONG else 4000)
        barra.setBackgroundTint(color(activity, R.color.texto))
        barra.setTextColor(color(activity, R.color.fondo))
        barra.setTextMaxLines(4)
        if (accion != null && alTocar != null) {
            barra.setAction(accion) { alTocar() }
            barra.setActionTextColor(color(activity, R.color.accion))
        }
        barra.show()
    }
}
