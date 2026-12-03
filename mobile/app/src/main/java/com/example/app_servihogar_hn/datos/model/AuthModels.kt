package com.example.app_servihogar_hn.datos.model

// Modelos que viajan entre la app y la API (mismos nombres de campos que los DTOs de C#).

data class RegistroRequest(val nombre: String, val correo: String, val password: String, val rol: String)

data class LoginRequest(val correo: String, val password: String)

data class VerificarCorreoRequest(val correo: String, val codigo: String)

data class CorreoRequest(val correo: String)

data class RestablecerPasswordRequest(val correo: String, val claveTemporal: String, val nuevaPassword: String)

data class GoogleLoginRequest(val idToken: String, val rol: String?)

data class RefreshRequest(val refreshToken: String)

data class LogoutRequest(val refreshToken: String, val tokenDispositivo: String?)

data class DispositivoRequest(val token: String)

data class UsuarioDto(
    val id: Int,
    val nombre: String,
    val correo: String,
    val rol: String,
    val estadoVerificacion: String,
    val motivoRechazo: String?,
    val correoVerificado: Boolean,
    val documentosCompletos: Boolean,
    val tienePassword: Boolean = true,
    // Perfil
    val telefono: String? = null,
    val direccion: String? = null,
    val especialidad: String? = null,
    val sobreMi: String? = null,
    val avatar: String? = null,
    val disponible: Boolean = true,
    val fotoPerfilId: Int? = null,
    val vinculadoGoogle: Boolean = false,
    val fechaRegistro: String? = null
)

/** PUT /api/auth/me. Los campos de tecnico (especialidad, sobreMi, disponible) la API los ignora para clientes. */
data class ActualizarPerfilRequest(
    val nombre: String,
    val telefono: String?,
    val direccion: String?,
    val avatar: String?,
    val especialidad: String? = null,
    val sobreMi: String? = null,
    val disponible: Boolean? = null
)

data class CambiarPasswordRequest(val passwordActual: String?, val passwordNueva: String)

data class ResenaPublicaDto(val calificacion: Int, val comentario: String, val fecha: String, val nombreCliente: String)

/** Perfil publico del tecnico (sin correo ni telefono). */
data class PerfilTecnicoDto(
    val id: Int,
    val nombre: String,
    val fotoPerfilId: Int?,
    val avatar: String?,
    val especialidad: String?,
    val sobreMi: String?,
    val verificado: Boolean,
    val calificacion: Double?,
    val totalResenas: Int,
    val trabajosFinalizados: Int,
    val miembroDesde: String?,
    val resenas: List<ResenaPublicaDto>
)

data class ResumenTecnicoDto(
    val trabajosFinalizados: Int,
    val serviciosActivos: Int,
    val ofertasPendientes: Int,
    val calificacion: Double?,
    val totalResenas: Int,
    val gananciasEstimadas: Double
)

data class OfertaEnviadaDto(
    val ofertaId: Int,
    val solicitudId: Int,
    val categoria: String,
    val descripcion: String,
    val nombreCliente: String,
    val precio: Double,
    val tiempoEstimado: String,
    val fechaCreacion: String,
    val estadoSolicitud: String,
    /** Pendiente, Aceptada o NoSeleccionada */
    val resultado: String
)

data class EliminarCuentaRequest(val password: String?)

/** Respuesta de login / google / refresh: access token corto + refresh token largo. */
data class AuthResponse(
    val accessToken: String,
    val accessTokenExpiracion: String,
    val refreshToken: String,
    val refreshTokenExpiracion: String,
    val usuario: UsuarioDto
)

data class MensajeResponse(val mensaje: String?)

data class TecnicoAdminDto(
    val id: Int,
    val nombre: String,
    val correo: String,
    val estadoVerificacion: String,
    val motivoRechazo: String?,
    val documentoDniId: Int?,
    val constanciaOficioId: Int?,
    val calificacionPromedio: Double?,
    val totalResenas: Int
)

data class VerificarTecnicoRequest(val estado: String, val motivo: String? = null)

/** Respuesta paginada estandar de la API. */
data class Pagina<T>(
    val items: List<T>,
    val pagina: Int,
    val tamano: Int,
    val total: Int,
    val totalPaginas: Int
)
