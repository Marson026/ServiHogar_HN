package com.example.app_servihogar_hn.vistas.autenticacion

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import androidx.lifecycle.viewModelScope
import com.example.app_servihogar_hn.datos.model.UsuarioDto
import com.example.app_servihogar_hn.datos.repository.AuthRepository
import com.example.app_servihogar_hn.datos.repository.Resultado
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.utilidades.Textos
import com.example.app_servihogar_hn.vistas.comun.BaseViewModel
import com.example.app_servihogar_hn.vistas.comun.Evento
import kotlinx.coroutines.launch

/** Navegaciones que la pantalla debe hacer despues de una accion de autenticacion. */
sealed class DestinoAuth {
    data class Inicio(val usuario: UsuarioDto) : DestinoAuth()
    data class VerificarCorreo(val correo: String) : DestinoAuth()
    data class Login(val correo: String?) : DestinoAuth()
    object CodigoEnviado : DestinoAuth()
}

/** ViewModel de Login, Registro, Verificacion de correo y Recuperacion de contrasena. */
class AuthViewModel : BaseViewModel() {

    private val repo = AuthRepository()

    private val _destino = MutableLiveData<Evento<DestinoAuth>>()
    val destino: LiveData<Evento<DestinoAuth>> = _destino

    fun login(correo: String, password: String) {
        if (correo.isBlank() || password.isBlank()) return avisar("Completa correo y contraseña")
        ejecutar({ repo.login(correo.trim(), password) }, alError = { error ->
            // La API responde 403 + codigo "CorreoNoVerificado" si falta verificar el correo.
            if (error.codigo == "CorreoNoVerificado") {
                avisar(error.mensaje)
                _destino.value = Evento(DestinoAuth.VerificarCorreo(correo.trim()))
            } else avisar(error.mensaje)
        }) { _destino.value = Evento(DestinoAuth.Inicio(it.usuario)) }
    }

    /**
     * El rol elegido solo aplica a cuentas NUEVAS. Si la cuenta ya existe con otro rol
     * (por ejemplo es Cliente y eligio Tecnico), se cierra la sesion y se explica el motivo,
     * en lugar de entrar en silencio con un rol distinto al que la persona eligio.
     * Los administradores siempre pueden entrar.
     */
    fun loginGoogle(idToken: String, rol: String?) {
        ejecutar({ repo.loginGoogle(idToken, rol) }) { respuesta ->
            val rolReal = respuesta.usuario.rol
            if (rol != null && rolReal != rol && rolReal != "Admin") {
                viewModelScope.launch {
                    repo.logout()
                    avisar("Esta cuenta de Google ya está registrada como ${Textos.rol(rolReal)}. " +
                        "Elige \"${Textos.rol(rolReal)}\" para entrar, o usa otra cuenta de Google para ser ${Textos.rol(rol)}.")
                }
            } else {
                _destino.value = Evento(DestinoAuth.Inicio(respuesta.usuario))
            }
        }
    }

    fun registrar(nombre: String, correo: String, password: String, confirmacion: String, rol: String) {
        val error = when {
            nombre.trim().length < 2 -> "Escribe tu nombre completo"
            !android.util.Patterns.EMAIL_ADDRESS.matcher(correo.trim()).matches() -> "El correo no es válido"
            password.length < 8 || !password.any { it.isDigit() } || !password.any { it.isLetter() } ->
                "La contraseña debe tener 8 caracteres, letras y números"
            password != confirmacion -> "Las contraseñas no coinciden"
            else -> null
        }
        if (error != null) return avisar(error)

        ejecutar({ repo.registro(nombre.trim(), correo.trim(), password, rol) }) {
            avisar(it)
            _destino.value = Evento(DestinoAuth.VerificarCorreo(correo.trim()))
        }
    }

    fun verificarCorreo(correo: String, codigo: String) {
        if (codigo.length != 6) return avisar("El código tiene 6 dígitos")
        ejecutar({ repo.verificarCorreo(correo, codigo) }) {
            avisar(it)
            _destino.value = Evento(DestinoAuth.Login(correo))
        }
    }

    fun reenviarCodigo(correo: String) {
        ejecutar({ repo.reenviarCodigo(correo) }) { avisar(it) }
    }

    fun olvidePassword(correo: String) {
        if (!android.util.Patterns.EMAIL_ADDRESS.matcher(correo.trim()).matches()) return avisar("Escribe un correo válido")
        ejecutar({ repo.olvidePassword(correo.trim()) }) {
            avisar(it)
            _destino.value = Evento(DestinoAuth.CodigoEnviado)
        }
    }

    fun restablecerPassword(correo: String, clave: String, nueva: String, confirmacion: String) {
        when {
            clave.isBlank() -> return avisar("Escribe la clave temporal que llegó a tu correo")
            nueva.length < 8 || !nueva.any { it.isDigit() } || !nueva.any { it.isLetter() } ->
                return avisar("La contraseña debe tener 8 caracteres, letras y números")
            nueva != confirmacion -> return avisar("Las contraseñas no coinciden")
        }
        ejecutar({ repo.restablecerPassword(correo.trim(), clave.trim(), nueva) }) {
            avisar(it)
            _destino.value = Evento(DestinoAuth.Login(correo.trim()))
        }
    }

    /** Refresca el perfil (por ejemplo para saber si el admin ya aprobo al tecnico). */
    fun refrescarPerfil(alTerminar: (UsuarioDto) -> Unit) {
        viewModelScope.launch {
            val r = repo.perfil()
            if (r is Resultado.Ok) alTerminar(r.valor)
        }
    }

    fun eliminarCuenta(password: String?, alTerminar: () -> Unit) {
        if (TokenManager.tienePassword && password.isNullOrBlank()) return avisar("Escribe tu contraseña para confirmar")
        ejecutar({ repo.eliminarCuenta(password) }) {
            avisar("Tu cuenta fue eliminada")
            alTerminar()
        }
    }

    fun logout(alTerminar: () -> Unit) {
        viewModelScope.launch {
            repo.logout()
            alTerminar()
        }
    }
}
