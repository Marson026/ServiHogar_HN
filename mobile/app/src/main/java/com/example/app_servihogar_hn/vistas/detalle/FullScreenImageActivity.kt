package com.example.app_servihogar_hn.vistas.detalle

import android.os.Bundle
import android.widget.Button
import android.widget.ImageView
import androidx.appcompat.app.AppCompatActivity
import androidx.lifecycle.lifecycleScope
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.utilidades.CargadorImagenes
import kotlinx.coroutines.launch

/**
 * Muestra una foto en pantalla completa. Antes recibia la foto en Base64 por una variable estatica;
 * ahora recibe el id del archivo y lo descarga de la API (con token).
 */
class FullScreenImageActivity : AppCompatActivity() {

    companion object {
        const val EXTRA_ARCHIVO_ID = "archivoId"
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_full_screen_image)

        val archivoId = intent.getIntExtra(EXTRA_ARCHIVO_ID, 0)
        val imagen = findViewById<ImageView>(R.id.ivFullScreen)

        lifecycleScope.launch {
            val bitmap = CargadorImagenes.obtener(archivoId)
            findViewById<android.view.View>(R.id.progreso).visibility = android.view.View.GONE
            if (bitmap != null) imagen.setImageBitmap(bitmap)
            else com.example.app_servihogar_hn.vistas.comun.Ui.aviso(this@FullScreenImageActivity, "No se pudo cargar la imagen")
        }

        findViewById<android.view.View>(R.id.btnCerrarFoto).setOnClickListener { finish() }
    }
}
