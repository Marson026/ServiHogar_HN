package com.example.app_servihogar_hn.vistas.inicio

import android.Manifest
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Bundle
import android.view.LayoutInflater
import android.view.View
import android.view.animation.AnimationUtils
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.autenticacion.LoginActivity
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.google.android.material.button.MaterialButton

/**
 * Bienvenida que se muestra SOLO la primera vez que se abre la app (3 pasos).
 * El ultimo paso explica para que se usa cada permiso ANTES de pedirlo (buena practica de Google Play).
 */
class BienvenidaActivity : AppCompatActivity() {

    companion object {
        private const val PREFS = "servihogar_app"
        private const val VISTA = "bienvenida_vista"

        fun yaSeMostro(context: Context) =
            context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getBoolean(VISTA, false)

        private fun marcarVista(context: Context) =
            context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putBoolean(VISTA, true).apply()
    }

    private data class Paso(val icono: Int, val logo: Boolean, val titulo: String, val texto: String)

    private val pasos = listOf(
        Paso(R.drawable.ic_logo, true, "Técnicos verificados en tu hogar",
            "Pide fontanería, electricidad, aire acondicionado, carpintería o línea blanca. Recibe ofertas, compáralas y elige."),
        Paso(R.drawable.ic_escudo, false, "Confianza en cada visita",
            "Cada técnico sube su DNI y su constancia de oficio, y un administrador los aprueba. Sigue tu servicio paso a paso y chatea con el técnico."),
        Paso(R.drawable.ic_campana, false, "Permisos que usamos",
            "Solo los pedimos cuando hacen falta. Puedes cambiarlos cuando quieras en Ajustes.")
    )
    private var actual = 0

    private val permisos = registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { terminar() }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_bienvenida)

        findViewById<TextView>(R.id.btnSaltar).setOnClickListener { terminar() }
        findViewById<MaterialButton>(R.id.btnSiguiente).setOnClickListener {
            if (actual < pasos.lastIndex) mostrar(actual + 1) else pedirPermisos()
        }
        dibujarPermisos()
        mostrar(0)
    }

    private fun mostrar(indice: Int) {
        actual = indice
        val paso = pasos[indice]
        val contenido = findViewById<View>(R.id.contenido)
        contenido.startAnimation(AnimationUtils.loadAnimation(this, android.R.anim.fade_in))

        val ilustracion = findViewById<ImageView>(R.id.ivIlustracion)
        ilustracion.setImageResource(paso.icono)
        ilustracion.imageTintList = if (paso.logo) null
            else android.content.res.ColorStateList.valueOf(Ui.color(this, R.color.marca))
        findViewById<TextView>(R.id.tvTitulo).text = paso.titulo
        findViewById<TextView>(R.id.tvTexto).text = paso.texto
        val esUltimo = indice == pasos.lastIndex
        findViewById<View>(R.id.listaPermisos).visibility = if (esUltimo) View.VISIBLE else View.GONE
        findViewById<View>(R.id.marcoIlustracion).visibility = if (esUltimo) View.GONE else View.VISIBLE
        findViewById<MaterialButton>(R.id.btnSiguiente).text = if (esUltimo) "Permitir y comenzar" else "Siguiente"
        findViewById<TextView>(R.id.btnSaltar).text = if (esUltimo) "Ahora no" else "Saltar"

        val puntos = findViewById<LinearLayout>(R.id.puntos)
        puntos.removeAllViews()
        pasos.indices.forEach { i ->
            puntos.addView(View(this).apply {
                val ancho = Ui.dp(context, if (i == indice) 24f else 8f)
                layoutParams = LinearLayout.LayoutParams(ancho, Ui.dp(context, 8f)).apply { marginEnd = Ui.dp(context, 6f) }
                Ui.redondear(this, if (i == indice) R.color.accion else R.color.borde, 4f)
            })
        }
    }

    private fun dibujarPermisos() {
        val lista = findViewById<LinearLayout>(R.id.listaPermisos)
        listOf(
            Triple(R.drawable.ic_ubicacion, "Ubicación GPS", "Para ubicar el servicio y mostrar a los técnicos las solicitudes cercanas."),
            Triple(R.drawable.ic_camara, "Cámara y fotos", "Para fotografiar el problema y la evidencia del trabajo."),
            Triple(R.drawable.ic_campana, "Notificaciones", "Para avisarte de ofertas, mensajes y cambios en tu servicio.")
        ).forEach { (icono, titulo, detalle) ->
            val fila = LayoutInflater.from(this).inflate(R.layout.item_opcion, lista, false)
            fila.findViewById<ImageView>(R.id.ivIcono).setImageResource(icono)
            fila.findViewById<TextView>(R.id.tvTexto).text = titulo
            fila.findViewById<TextView>(R.id.tvDetalle).apply { text = detalle; visibility = View.VISIBLE }
            fila.findViewById<View>(R.id.ivFlecha).visibility = View.GONE
            fila.isClickable = false
            lista.addView(fila)
        }
    }

    /** Se piden ubicacion y notificaciones; la camara se pide al momento de tomar una foto. */
    private fun pedirPermisos() {
        val lista = mutableListOf(Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION)
        if (Build.VERSION.SDK_INT >= 33) lista += Manifest.permission.POST_NOTIFICATIONS
        permisos.launch(lista.toTypedArray())
    }

    private fun terminar() {
        marcarVista(this)
        startActivity(Intent(this, LoginActivity::class.java))
        finish()
    }
}
