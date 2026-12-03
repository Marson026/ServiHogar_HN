package com.example.app_servihogar_hn.vistas.detalle

import android.graphics.drawable.GradientDrawable
import android.os.Bundle
import android.view.Gravity
import android.widget.EditText
import android.widget.ImageButton
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.lifecycleScope
import androidx.lifecycle.repeatOnLifecycle
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.Estados
import com.example.app_servihogar_hn.utilidades.DateUtils
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.vistas.comun.AvatarView
import com.example.app_servihogar_hn.vistas.comun.Ui
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/**
 * Chat basico cliente <-> tecnico asignado.
 *  - El mensaje "mio" se detecta por el ID del usuario.
 *  - Se actualiza solo cada 5 segundos mientras la pantalla esta abierta.
 *  - No baja la pantalla si la persona esta leyendo mensajes viejos.
 *  - El mensaje aparece al instante (⏱). Sin internet queda en cola y se envia solo al volver la conexion.
 */
class ChatActivity : AppCompatActivity() {

    private val vm: DetalleViewModel by viewModels()
    private var solicitudId = 0

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_chat)
        solicitudId = intent.getIntExtra("solicitudId", 0)
        findViewById<ImageButton>(R.id.btnAtras).setOnClickListener { finish() }

        val contenedor = findViewById<LinearLayout>(R.id.contenedorMensajes)
        val scroll = findViewById<ScrollView>(R.id.scrollMensajes)
        val etMensaje = findViewById<EditText>(R.id.etMensaje)
        val btnEnviar = findViewById<ImageButton>(R.id.btnEnviar)

        vm.detalle.observe(this) { d ->
            val soyCliente = TokenManager.rol == "Cliente"
            val otro = if (soyCliente) d.nombreTecnico else d.nombreCliente
            findViewById<TextView>(R.id.tvTituloChat).text = otro ?: "Chat"
            findViewById<TextView>(R.id.tvEstadoChat).text = "${Ui.nombreCategoria(d.categoria)} · ${Estados.texto(d.estado)}"
            findViewById<AvatarView>(R.id.avOtro).mostrar(otro, if (soyCliente) d.avatarTecnico else d.avatarCliente,
                if (soyCliente) d.fotoTecnicoId else d.fotoClienteId, verificado = soyCliente)
            val puedeEscribir = d.puedeChatear
            etMensaje.isEnabled = puedeEscribir
            btnEnviar.isEnabled = puedeEscribir
            if (!puedeEscribir) etMensaje.hint = "El chat está cerrado"
        }

        var cantidadAnterior = 0
        vm.mensajes.observe(this) { lista ->
            val estabaAbajo = !scroll.canScrollVertically(1)
            val ultimoEsMio = lista.lastOrNull()?.emisorId == TokenManager.usuarioId
            val hayNuevos = lista.size > cantidadAnterior
            val primeraCarga = cantidadAnterior == 0
            cantidadAnterior = lista.size

            contenedor.removeAllViews()
            if (lista.isEmpty()) contenedor.addView(TextView(this).apply {
                text = "Aún no hay mensajes. Saluda y coordina la visita."
                gravity = Gravity.CENTER
                setTextColor(Ui.color(context, R.color.texto_sec))
                setPadding(0, Ui.dp(context, 40f), 0, 0)
            })
            var diaAnterior = ""
            lista.forEach { m ->
                val esMio = m.emisorId == TokenManager.usuarioId
                val fecha = DateUtils.formatear(m.fechaEnvio)
                val dia = fecha.substringBefore(" ")
                if (dia != diaAnterior) {
                    diaAnterior = dia
                    contenedor.addView(TextView(this).apply {
                        text = dia
                        textSize = 11f
                        gravity = Gravity.CENTER
                        setTextColor(Ui.color(context, R.color.texto_sec))
                        setPadding(0, Ui.dp(context, 10f), 0, Ui.dp(context, 4f))
                    })
                }
                contenedor.addView(burbuja(m.texto, fecha.substringAfter(" "), esMio, m.pendiente))
            }
            if (primeraCarga || (hayNuevos && (estabaAbajo || ultimoEsMio))) {
                scroll.post { scroll.fullScroll(ScrollView.FOCUS_DOWN) }
            } else if (hayNuevos) {
                Ui.aviso(this, "Nuevo mensaje abajo", "Ver") { scroll.fullScroll(ScrollView.FOCUS_DOWN) }
            }
        }

        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }

        btnEnviar.setOnClickListener {
            val texto = etMensaje.text.toString()
            if (texto.isNotBlank()) {
                // Aparece al instante con ⏱; si el servidor lo rechaza, el texto vuelve a la caja.
                etMensaje.text.clear()
                vm.enviarMensaje(texto) { rechazado -> if (etMensaje.text.isBlank()) etMensaje.setText(rechazado) }
            }
        }
        vm.cargando.observe(this) { cargando -> if (!cargando) btnEnviar.isEnabled = etMensaje.isEnabled }

        vm.cargar(solicitudId)

        // Actualizacion automatica solo mientras la pantalla esta visible.
        lifecycleScope.launch {
            repeatOnLifecycle(Lifecycle.State.STARTED) {
                while (true) {
                    vm.cargarMensajes(solicitudId, silencioso = true)
                    delay(5_000)
                }
            }
        }
    }

    /** Burbuja redondeada: las mias a la derecha en azul; las del otro a la izquierda en gris. */
    private fun burbuja(texto: String, hora: String, esMio: Boolean, pendiente: Boolean = false): LinearLayout {
        val r = Ui.dp(this, 18f).toFloat()
        val pico = Ui.dp(this, 4f).toFloat()
        val fila = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = if (esMio) Gravity.END else Gravity.START
            setPadding(0, Ui.dp(context, 3f), 0, Ui.dp(context, 3f))
        }
        val globo = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(Ui.dp(context, 14f), Ui.dp(context, 9f), Ui.dp(context, 14f), Ui.dp(context, 7f))
            background = GradientDrawable().apply {
                setColor(Ui.color(context, if (esMio) R.color.marca else R.color.superficie))
                cornerRadii = if (esMio) floatArrayOf(r, r, r, r, pico, pico, r, r) else floatArrayOf(r, r, r, r, r, r, pico, pico)
                if (!esMio) setStroke(Ui.dp(context, 1f), Ui.color(context, R.color.borde))
            }
            layoutParams = LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT).apply {
                if (esMio) marginStart = Ui.dp(context, 56f) else marginEnd = Ui.dp(context, 56f)
            }
        }
        globo.addView(TextView(this).apply {
            this.text = texto
            textSize = 15f
            setTextColor(Ui.color(context, if (esMio) R.color.sobre_marca else R.color.texto))
        })
        globo.addView(TextView(this).apply {
            this.text = when { pendiente -> "$hora ⏱"; esMio -> "$hora ✓"; else -> hora }
            textSize = 10f
            alpha = 0.75f
            gravity = Gravity.END
            setTextColor(Ui.color(context, if (esMio) R.color.sobre_marca else R.color.texto_sec))
        })
        if (pendiente) globo.alpha = 0.7f
        fila.addView(globo)
        return fila
    }
}
