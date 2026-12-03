package com.example.app_servihogar_hn.vistas.perfil

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import com.example.app_servihogar_hn.datos.model.ActualizarPerfilRequest
import com.example.app_servihogar_hn.datos.model.PerfilTecnicoDto
import com.example.app_servihogar_hn.datos.model.ResumenTecnicoDto
import com.example.app_servihogar_hn.datos.model.UsuarioDto
import com.example.app_servihogar_hn.datos.repository.AuthRepository
import com.example.app_servihogar_hn.utilidades.Imagenes
import com.example.app_servihogar_hn.vistas.comun.BaseViewModel
import com.example.app_servihogar_hn.vistas.comun.Evento

/** ViewModel de "Mi perfil" y del perfil publico del tecnico. */
class PerfilViewModel : BaseViewModel() {

    private val repo = AuthRepository()

    private val _usuario = MutableLiveData<UsuarioDto>()
    val usuario: LiveData<UsuarioDto> = _usuario

    private val _resumen = MutableLiveData<ResumenTecnicoDto>()
    val resumen: LiveData<ResumenTecnicoDto> = _resumen

    private val _perfilTecnico = MutableLiveData<PerfilTecnicoDto>()
    val perfilTecnico: LiveData<PerfilTecnicoDto> = _perfilTecnico

    private val _passwordCambiada = MutableLiveData<Evento<Boolean>>()
    val passwordCambiada: LiveData<Evento<Boolean>> = _passwordCambiada

    fun cargar(esTecnico: Boolean) {
        ejecutar({ repo.perfil() }) { _usuario.value = it }
        if (esTecnico) ejecutar({ repo.resumenTecnico() }, alError = { }) { _resumen.value = it }
    }

    fun guardar(datos: ActualizarPerfilRequest) {
        val telefono = datos.telefono?.trim().orEmpty()
        when {
            datos.nombre.trim().length < 2 -> return avisar("Escribe tu nombre completo")
            telefono.isNotEmpty() && telefono.count { it.isDigit() } < 8 -> return avisar("El teléfono debe tener al menos 8 dígitos")
        }
        ejecutar({ repo.actualizarPerfil(datos) }, alError = { e ->
            if (e.sinConexion) {
                // Sin internet: se guarda y se envia solo al volver la conexion.
                com.example.app_servihogar_hn.utilidades.ColaEnvios.agregar(
                    com.example.app_servihogar_hn.utilidades.ColaEnvios.Tipo.PERFIL, perfil = datos)
                avisar("Sin internet: tus cambios se guardarán al volver la conexión ⏱")
            } else avisar(e.mensaje)
        }) {
            _usuario.value = it
            avisar("Perfil actualizado")
        }
    }

    /** Cambia solo la disponibilidad (interruptor del tecnico), conservando los demas datos. */
    fun cambiarDisponible(actual: UsuarioDto, disponible: Boolean) {
        ejecutar({ repo.actualizarPerfil(datosDe(actual).copy(disponible = disponible)) }) {
            _usuario.value = it
            avisar(if (disponible) "Ahora recibes solicitudes cercanas" else "Quedaste como no disponible")
        }
    }

    fun subirFoto(bytes: ByteArray) {
        ejecutar({ repo.subirFotoPerfil(Imagenes.parte("foto", bytes, "perfil.jpg")) }) {
            _usuario.value = it
            avisar("Foto actualizada")
        }
    }

    fun quitarFoto() {
        ejecutar({ repo.eliminarFotoPerfil() }) {
            _usuario.value = it
            avisar("Foto eliminada")
        }
    }

    /** Elige un avatar ilustrado. Si habia foto, se quita para que se vea el avatar. */
    fun elegirAvatar(actual: UsuarioDto, avatar: String) {
        ejecutar({
            if (actual.fotoPerfilId != null) repo.eliminarFotoPerfil()
            repo.actualizarPerfil(datosDe(actual).copy(avatar = avatar))
        }) {
            _usuario.value = it
            avisar("Avatar actualizado")
        }
    }

    fun cambiarPassword(actual: String?, nueva: String, confirmacion: String) {
        when {
            nueva.length < 8 || !nueva.any { it.isDigit() } || !nueva.any { it.isLetter() } ->
                return avisar("La contraseña debe tener 8 caracteres, letras y números")
            nueva != confirmacion -> return avisar("Las contraseñas no coinciden")
        }
        ejecutar({ repo.cambiarPassword(actual, nueva) }) {
            avisar(it)
            _passwordCambiada.value = Evento(true)
        }
    }

    fun cargarPerfilTecnico(id: Int) = ejecutar({ repo.perfilTecnico(id) }) { _perfilTecnico.value = it }

    private fun datosDe(u: UsuarioDto) = ActualizarPerfilRequest(
        nombre = u.nombre, telefono = u.telefono, direccion = u.direccion, avatar = u.avatar,
        especialidad = u.especialidad, sobreMi = u.sobreMi, disponible = u.disponible
    )
}
