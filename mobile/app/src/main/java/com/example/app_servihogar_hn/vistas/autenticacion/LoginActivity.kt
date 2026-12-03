package com.example.app_servihogar_hn.vistas.autenticacion

import androidx.appcompat.app.AlertDialog
import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.widget.Button
import android.widget.EditText
import android.widget.TextView
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.credentials.CredentialManager
import androidx.credentials.CustomCredential
import androidx.credentials.GetCredentialRequest
import androidx.credentials.exceptions.GetCredentialCancellationException
import androidx.credentials.exceptions.GetCredentialException
import androidx.credentials.exceptions.NoCredentialException
import androidx.lifecycle.lifecycleScope
import com.example.app_servihogar_hn.BuildConfig
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.datos.model.UsuarioDto
import com.example.app_servihogar_hn.utilidades.Notificaciones
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.vistas.solicitudes.ListaSolicitudesActivity
import com.example.app_servihogar_hn.vistas.tecnico.DocumentosTecnicoActivity
import com.google.android.libraries.identity.googleid.GetGoogleIdOption
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential
import kotlinx.coroutines.launch

class LoginActivity : AppCompatActivity() {

    companion object {
        const val EXTRA_SESION_EXPIRADA = "sesionExpirada"
        const val EXTRA_CORREO = "correo"

        /** Decide a que pantalla va el usuario despues de iniciar sesion, segun su rol. */
        fun abrirInicio(context: Context, usuario: UsuarioDto) {
            Notificaciones.registrarDispositivo(context)
            irAPantallaInicial(context, usuario.rol, usuario.estadoVerificacion, usuario.documentosCompletos)
        }

        /** Misma regla por rol cuando la app se abre con la sesion ya guardada. */
        private fun irAPantallaInicial(context: Context, rol: String?, estado: String?, documentosCompletos: Boolean) {
            val destino = if (rol == "Tecnico" && estado != "Aprobado" && !documentosCompletos)
                DocumentosTecnicoActivity::class.java
            else
                ListaSolicitudesActivity::class.java
            context.startActivity(Intent(context, destino).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK))
        }
    }

    private val vm: AuthViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        // La primera vez que se abre la app se muestra la bienvenida.
        if (!com.example.app_servihogar_hn.vistas.inicio.BienvenidaActivity.yaSeMostro(this)) {
            startActivity(Intent(this, com.example.app_servihogar_hn.vistas.inicio.BienvenidaActivity::class.java))
            finish()
            return
        }

        // Si ya hay una sesion guardada (cifrada), se entra directo sin pedir la contrasena.
        if (TokenManager.estaAutenticado() && !intent.getBooleanExtra(EXTRA_SESION_EXPIRADA, false)) {
            Notificaciones.registrarDispositivo(this) // asi los avisos llegan aunque no vuelva a iniciar sesion
            irAPantallaInicial(this, TokenManager.rol, TokenManager.estadoVerificacion, TokenManager.documentosCompletos)
            finish()
            return
        }

        setContentView(R.layout.activity_login)

        val etCorreo = findViewById<EditText>(R.id.etCorreo)
        val etPassword = findViewById<EditText>(R.id.etPassword)
        val btnLogin = findViewById<Button>(R.id.btnLogin)
        val btnGoogle = findViewById<Button>(R.id.btnGoogle)

        intent.getStringExtra(EXTRA_CORREO)?.let { etCorreo.setText(it) }
        if (intent.getBooleanExtra(EXTRA_SESION_EXPIRADA, false)) {
            Ui.aviso(this, "Tu sesión expiró. Inicia sesión de nuevo.")
        }

        btnLogin.setOnClickListener { vm.login(etCorreo.text.toString(), etPassword.text.toString()) }
        // "Listo" en el teclado inicia sesion directamente.
        etPassword.setOnEditorActionListener { _, accion, _ ->
            if (accion == android.view.inputmethod.EditorInfo.IME_ACTION_DONE) { btnLogin.performClick(); true } else false
        }
        btnGoogle.setOnClickListener { elegirRolYEntrarConGoogle() }

        findViewById<TextView>(R.id.tvIrRegistro).setOnClickListener {
            startActivity(Intent(this, RegistroActivity::class.java))
        }
        findViewById<TextView>(R.id.tvOlvidePassword).setOnClickListener {
            startActivity(Intent(this, RecuperarPasswordActivity::class.java).putExtra(EXTRA_CORREO, etCorreo.text.toString()))
        }

        vm.cargando.observe(this) { cargando ->
            btnLogin.isEnabled = !cargando
            btnGoogle.isEnabled = !cargando
        }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        vm.destino.observe(this) { evento ->
            when (val destino = evento.consumir()) {
                is DestinoAuth.Inicio -> abrirInicio(this, destino.usuario)
                is DestinoAuth.VerificarCorreo -> startActivity(
                    Intent(this, VerificarCorreoActivity::class.java).putExtra(EXTRA_CORREO, destino.correo)
                )
                else -> Unit
            }
        }
    }

    /**
     * Se pregunta el tipo de cuenta. Para cuentas nuevas define el rol; si la cuenta ya existe
     * con otro rol, AuthViewModel cierra la sesion y explica por que (no se entra en silencio).
     */
    private fun elegirRolYEntrarConGoogle() {
        if (BuildConfig.GOOGLE_WEB_CLIENT_ID.isBlank()) {
            Ui.aviso(this, "Google no está configurado (google.webClientId en local.properties)")
            return
        }
        val roles = arrayOf("Cliente", "Tecnico")
        AlertDialog.Builder(this)
            .setTitle("¿Cómo quieres entrar?")
            .setItems(arrayOf("Cliente (solicito servicios)", "Técnico (ofrezco servicios)")) { _, i -> entrarConGoogle(roles[i]) }
            .show()
    }

    /**
     * OAuth 2.0 / OpenID Connect con Credential Manager:
     * 1. Android muestra las cuentas de Google del telefono.
     * 2. Google entrega un id_token firmado para nuestro Client ID.
     * 3. La app envia ese id_token a POST /api/auth/google; la API lo valida con Google y devuelve SUS tokens.
     */
    private fun entrarConGoogle(rol: String) {
        val opcionGoogle = GetGoogleIdOption.Builder()
            .setFilterByAuthorizedAccounts(false)
            .setServerClientId(BuildConfig.GOOGLE_WEB_CLIENT_ID)
            .build()
        val peticion = GetCredentialRequest.Builder().addCredentialOption(opcionGoogle).build()

        lifecycleScope.launch {
            try {
                val resultado = CredentialManager.create(this@LoginActivity).getCredential(this@LoginActivity, peticion)
                val credencial = resultado.credential
                if (credencial is CustomCredential && credencial.type == GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL) {
                    val google = GoogleIdTokenCredential.createFrom(credencial.data)
                    vm.loginGoogle(google.idToken, rol)
                } else {
                    Ui.aviso(this@LoginActivity, "Tipo de credencial no soportado")
                }
            } catch (e: GetCredentialCancellationException) {
                // El usuario cerro la ventana de Google: no se muestra error.
            } catch (e: NoCredentialException) {
                Ui.aviso(this@LoginActivity, "No hay cuentas de Google en este teléfono. Agrega una en Ajustes.")
            } catch (e: GetCredentialException) {
                Ui.aviso(this@LoginActivity, "No se pudo iniciar con Google: ${e.message}")
            }
        }
    }
}
