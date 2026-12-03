package com.example.app_servihogar_hn.vistas.detalle

import android.app.Activity
import android.content.Intent
import android.os.Bundle
import android.speech.RecognizerIntent
import android.widget.Button
import android.widget.ImageButton
import android.widget.RatingBar
import android.widget.TextView
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.AvatarView
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout
import java.util.Locale

/** "¡Servicio finalizado!": el cliente califica al tecnico (1 a 5 estrellas) y deja un comentario. */
class CalificarActivity : AppCompatActivity() {

    private val vm: DetalleViewModel by viewModels()
    private var enviada = false

    private val dictado = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { r ->
        if (r.resultCode == Activity.RESULT_OK) {
            r.data?.getStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS)?.firstOrNull()?.let {
                findViewById<TextInputEditText>(R.id.etComentario).append("$it ")
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_calificar)
        val solicitudId = intent.getIntExtra("solicitudId", 0)
        findViewById<ImageButton>(R.id.btnAtras).setOnClickListener { finish() }

        val estrellas = findViewById<RatingBar>(R.id.rbEstrellas)
        val tvTexto = findViewById<TextView>(R.id.tvTextoEstrellas)
        estrellas.setOnRatingBarChangeListener { _, valor, _ ->
            tvTexto.text = when (valor.toInt()) {
                1 -> "Muy malo"; 2 -> "Malo"; 3 -> "Regular"; 4 -> "Bueno"; 5 -> "¡Excelente!"; else -> "Toca las estrellas"
            }
        }

        val capa = findViewById<TextInputEditText>(R.id.etComentario).parent.parent as TextInputLayout
        capa.setEndIconOnClickListener {
            val intent = Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                .putExtra(RecognizerIntent.EXTRA_LANGUAGE, Locale.getDefault())
            try { dictado.launch(intent) } catch (e: Exception) { Ui.aviso(this, "El dictado no está disponible en este teléfono") }
        }

        val btnEnviar = findViewById<Button>(R.id.btnEnviarResena)
        btnEnviar.setOnClickListener {
            if (estrellas.rating < 1f) return@setOnClickListener Ui.aviso(this, "Toca las estrellas para calificar (1 a 5)")
            enviada = true
            vm.calificar(estrellas.rating.toInt(), findViewById<TextInputEditText>(R.id.etComentario).text.toString().trim())
        }

        vm.detalle.observe(this) { d ->
            if (enviada && d.resena != null) { finish(); return@observe }
            val tecnico = d.nombreTecnico ?: "el técnico"
            findViewById<AvatarView>(R.id.avTecnico).mostrar(tecnico, d.avatarTecnico, d.fotoTecnicoId, verificado = true)
            findViewById<TextView>(R.id.tvTecnico).text = tecnico
            findViewById<TextView>(R.id.tvServicio).text = Ui.nombreCategoria(d.categoria)
            findViewById<TextView>(R.id.tvPrecio).text = d.ofertas.firstOrNull { it.aceptada }?.let { "L %.2f".format(it.precio) } ?: ""
        }
        vm.cargando.observe(this) { btnEnviar.isEnabled = !it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        // Sin internet: la calificacion queda guardada y se envia sola; se cierra la pantalla.
        vm.encolado.observe(this) { it.consumir()?.let { msg ->
            android.widget.Toast.makeText(this, msg, android.widget.Toast.LENGTH_LONG).show(); finish()
        } }
        vm.cargar(solicitudId)
    }
}
