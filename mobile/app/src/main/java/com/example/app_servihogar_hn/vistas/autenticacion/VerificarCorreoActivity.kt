package com.example.app_servihogar_hn.vistas.autenticacion

import android.content.Intent
import android.os.Bundle
import android.widget.Button
import android.widget.EditText
import android.widget.TextView
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.Ui

/** NUEVA pantalla: el usuario escribe el codigo de 6 digitos que recibio en su correo. */
class VerificarCorreoActivity : AppCompatActivity() {

    private val vm: AuthViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_verificar_correo)
        Ui.barra(this, "Verificar correo")

        val correo = intent.getStringExtra(LoginActivity.EXTRA_CORREO).orEmpty()
        val etCodigo = findViewById<EditText>(R.id.etCodigo)
        val btnVerificar = findViewById<Button>(R.id.btnVerificar)

        findViewById<TextView>(R.id.tvInstrucciones).text =
            "Enviamos un código a $correo. Escríbelo aquí para activar tu cuenta (vence en 15 minutos)."

        btnVerificar.setOnClickListener { vm.verificarCorreo(correo, etCodigo.text.toString().trim()) }
        findViewById<TextView>(R.id.tvReenviar).setOnClickListener { vm.reenviarCodigo(correo) }

        vm.cargando.observe(this) { btnVerificar.isEnabled = !it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        vm.destino.observe(this) { evento ->
            val destino = evento.consumir()
            if (destino is DestinoAuth.Login) {
                startActivity(
                    Intent(this, LoginActivity::class.java)
                        .putExtra(LoginActivity.EXTRA_CORREO, destino.correo)
                        .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP or Intent.FLAG_ACTIVITY_NEW_TASK)
                )
                finish()
            }
        }
    }
}
