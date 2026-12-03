package com.example.app_servihogar_hn.vistas.autenticacion

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.TextView
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.google.android.material.button.MaterialButtonToggleGroup

/** Registro con correo: al terminar se envia un codigo de verificacion al correo. */
class RegistroActivity : AppCompatActivity() {

    private val vm: AuthViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_registro)
        Ui.barra(this, "Crear cuenta", "Te tomará menos de un minuto")

        val etNombre = findViewById<EditText>(R.id.etNombre)
        val etCorreo = findViewById<EditText>(R.id.etCorreo)
        val etPassword = findViewById<EditText>(R.id.etPassword)
        val etConfirmar = findViewById<EditText>(R.id.etConfirmar)
        val grupoRol = findViewById<MaterialButtonToggleGroup>(R.id.grupoRol)
        val tvDescripcion = findViewById<TextView>(R.id.tvDescripcionRol)
        val avisoTecnico = findViewById<View>(R.id.tvAvisoTecnico)
        val btnRegistrar = findViewById<Button>(R.id.btnRegistrar)

        // A la API se envia el valor sin tilde ("Tecnico"); solo Cliente y Tecnico (la API rechaza "Admin").
        fun rolElegido() = if (grupoRol.checkedButtonId == R.id.btnRolTecnico) "Tecnico" else "Cliente"

        grupoRol.addOnButtonCheckedListener { _, _, _ ->
            val tecnico = rolElegido() == "Tecnico"
            avisoTecnico.visibility = if (tecnico) View.VISIBLE else View.GONE
            tvDescripcion.text = if (tecnico) "Ofrezco mis servicios a clientes cercanos." else "Solicito servicios para mi casa."
        }

        btnRegistrar.setOnClickListener {
            vm.registrar(
                etNombre.text.toString(), etCorreo.text.toString(),
                etPassword.text.toString(), etConfirmar.text.toString(), rolElegido()
            )
        }

        vm.cargando.observe(this) { btnRegistrar.isEnabled = !it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        vm.destino.observe(this) { evento ->
            val destino = evento.consumir()
            if (destino is DestinoAuth.VerificarCorreo) {
                startActivity(Intent(this, VerificarCorreoActivity::class.java).putExtra(LoginActivity.EXTRA_CORREO, destino.correo))
                finish()
            }
        }
    }
}
