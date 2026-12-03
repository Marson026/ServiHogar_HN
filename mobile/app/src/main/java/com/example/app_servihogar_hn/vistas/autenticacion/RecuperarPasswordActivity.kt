package com.example.app_servihogar_hn.vistas.autenticacion

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.Ui

/**
 * NUEVA pantalla de recuperacion de contrasena (dos pasos):
 *  1. POST /api/auth/forgot-password -> la API envia una clave temporal al correo.
 *  2. POST /api/auth/reset-password  -> con la clave temporal se define una contrasena nueva.
 */
class RecuperarPasswordActivity : AppCompatActivity() {

    private val vm: AuthViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_recuperar_password)
        Ui.barra(this, "Recuperar contraseña")

        val etCorreo = findViewById<EditText>(R.id.etCorreo)
        val panel = findViewById<LinearLayout>(R.id.panelRestablecer)
        val btnEnviar = findViewById<Button>(R.id.btnEnviarClave)
        val btnRestablecer = findViewById<Button>(R.id.btnRestablecer)
        etCorreo.setText(intent.getStringExtra(LoginActivity.EXTRA_CORREO))

        btnEnviar.setOnClickListener { vm.olvidePassword(etCorreo.text.toString()) }
        btnRestablecer.setOnClickListener {
            vm.restablecerPassword(
                etCorreo.text.toString(),
                findViewById<EditText>(R.id.etClave).text.toString(),
                findViewById<EditText>(R.id.etNueva).text.toString(),
                findViewById<EditText>(R.id.etConfirmar).text.toString()
            )
        }

        vm.cargando.observe(this) { cargando ->
            btnEnviar.isEnabled = !cargando
            btnRestablecer.isEnabled = !cargando
        }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        vm.destino.observe(this) { evento ->
            when (val destino = evento.consumir()) {
                DestinoAuth.CodigoEnviado -> panel.visibility = View.VISIBLE
                is DestinoAuth.Login -> {
                    startActivity(
                        Intent(this, LoginActivity::class.java)
                            .putExtra(LoginActivity.EXTRA_CORREO, destino.correo)
                            .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP or Intent.FLAG_ACTIVITY_NEW_TASK)
                    )
                    finish()
                }
                else -> Unit
            }
        }
    }
}
