package com.example.app_servihogar_hn.datos.remote

import com.example.app_servihogar_hn.datos.model.*
import okhttp3.MultipartBody
import okhttp3.RequestBody
import okhttp3.ResponseBody
import retrofit2.Call
import retrofit2.Response
import retrofit2.http.*

/** Endpoints de la API ServiHogar HN (rutas alineadas con la rubrica del proyecto). */
interface ApiService {

    // ---------------- Autenticacion ----------------
    @POST("api/auth/register")
    suspend fun registro(@Body body: RegistroRequest): Response<MensajeResponse>

    @POST("api/auth/verify-email")
    suspend fun verificarCorreo(@Body body: VerificarCorreoRequest): Response<MensajeResponse>

    @POST("api/auth/resend-code")
    suspend fun reenviarCodigo(@Body body: CorreoRequest): Response<MensajeResponse>

    @POST("api/auth/login")
    suspend fun login(@Body body: LoginRequest): Response<AuthResponse>

    @POST("api/auth/google")
    suspend fun loginGoogle(@Body body: GoogleLoginRequest): Response<AuthResponse>

    @POST("api/auth/forgot-password")
    suspend fun olvidePassword(@Body body: CorreoRequest): Response<MensajeResponse>

    @POST("api/auth/reset-password")
    suspend fun restablecerPassword(@Body body: RestablecerPasswordRequest): Response<MensajeResponse>

    @POST("api/auth/logout")
    suspend fun logout(@Body body: LogoutRequest): Response<Unit>

    @GET("api/auth/me")
    suspend fun perfil(): Response<UsuarioDto>

    /** Elimina la cuenta (requisito de Google Play). DELETE con cuerpo: se declara con @HTTP. */
    @HTTP(method = "DELETE", path = "api/auth/me", hasBody = true)
    suspend fun eliminarCuenta(@Body body: EliminarCuentaRequest): Response<Unit>

    // ---------------- Perfil ----------------
    @PUT("api/auth/me")
    suspend fun actualizarPerfil(@Body body: ActualizarPerfilRequest): Response<UsuarioDto>

    @Multipart
    @POST("api/auth/me/foto")
    suspend fun subirFotoPerfil(@Part foto: MultipartBody.Part): Response<UsuarioDto>

    @DELETE("api/auth/me/foto")
    suspend fun eliminarFotoPerfil(): Response<UsuarioDto>

    @POST("api/auth/cambiar-password")
    suspend fun cambiarPassword(@Body body: CambiarPasswordRequest): Response<MensajeResponse>

    @GET("api/tecnicos/{id}/perfil")
    suspend fun perfilTecnico(@Path("id") id: Int): Response<PerfilTecnicoDto>

    @GET("api/tecnicos/me/resumen")
    suspend fun resumenTecnico(): Response<ResumenTecnicoDto>

    @GET("api/tecnicos/me/ofertas")
    suspend fun ofertasEnviadas(@Query("pagina") pagina: Int = 1, @Query("tamano") tamano: Int = 50): Response<Pagina<OfertaEnviadaDto>>

    /** Llamada sincrona: la usa TokenAuthenticator (OkHttp) para renovar el access token. */
    @POST("api/auth/refresh")
    fun refrescarSync(@Body body: RefreshRequest): Call<AuthResponse>

    @POST("api/dispositivos")
    suspend fun registrarDispositivo(@Body body: DispositivoRequest): Response<Unit>

    // ---------------- Solicitudes ----------------
    @GET("api/solicitudes")
    suspend fun listarSolicitudes(@Query("pagina") pagina: Int = 1, @Query("tamano") tamano: Int = 50): Response<Pagina<SolicitudListado>>

    @GET("api/solicitudes/cercanas")
    suspend fun solicitudesCercanas(
        @Query("lat") lat: Double, @Query("lng") lng: Double, @Query("radioKm") radioKm: Double,
        @Query("pagina") pagina: Int = 1, @Query("tamano") tamano: Int = 50
    ): Response<Pagina<SolicitudListado>>

    @GET("api/solicitudes/{id}")
    suspend fun obtenerSolicitud(@Path("id") id: Int): Response<SolicitudDetalle>

    /** multipart/form-data: campos de texto + hasta 5 fotos en el campo "fotos". */
    @Multipart
    @POST("api/solicitudes")
    suspend fun crearSolicitud(
        @Part("categoria") categoria: RequestBody,
        @Part("descripcion") descripcion: RequestBody,
        @Part("latitud") latitud: RequestBody?,
        @Part("longitud") longitud: RequestBody?,
        @Part fotos: List<MultipartBody.Part>
    ): Response<SolicitudDetalle>

    @POST("api/solicitudes/{id}/ofertas")
    suspend fun crearOferta(@Path("id") id: Int, @Body body: CrearOfertaRequest): Response<OfertaDto>

    @POST("api/solicitudes/{id}/cancelar")
    suspend fun cancelarSolicitud(@Path("id") id: Int, @Body body: MotivoRequest): Response<Unit>

    @POST("api/solicitudes/{id}/republicar")
    suspend fun republicar(@Path("id") id: Int): Response<SolicitudDetalle>

    @PUT("api/ofertas/{id}")
    suspend fun editarOferta(@Path("id") ofertaId: Int, @Body body: CrearOfertaRequest): Response<OfertaDto>

    @DELETE("api/ofertas/{id}")
    suspend fun retirarOferta(@Path("id") ofertaId: Int): Response<Unit>

    @POST("api/servicios/{id}/retirarse")
    suspend fun retirarse(@Path("id") id: Int, @Body body: MotivoRequest): Response<Unit>

    @POST("api/servicios/{id}/conformidad")
    suspend fun conformidad(@Path("id") id: Int, @Body body: ConformidadRequest): Response<Unit>

    @GET("api/solicitudes/{id}/mensajes")
    suspend fun listarMensajes(@Path("id") id: Int): Response<List<MensajeDto>>

    @POST("api/solicitudes/{id}/mensajes")
    suspend fun enviarMensaje(@Path("id") id: Int, @Body body: CrearMensajeRequest): Response<MensajeDto>

    @POST("api/ofertas/{id}/aceptar")
    suspend fun aceptarOferta(@Path("id") ofertaId: Int): Response<Unit>

    // ---------------- Servicio (solicitud ya aceptada) ----------------
    @PATCH("api/servicios/{id}/estado")
    suspend fun actualizarEstado(@Path("id") id: Int, @Body body: ActualizarEstadoRequest): Response<Unit>

    @Multipart
    @POST("api/servicios/{id}/evidencias")
    suspend fun subirEvidencias(
        @Path("id") id: Int,
        @Part fotos: List<MultipartBody.Part>,
        @Part("notas") notas: RequestBody? = null
    ): Response<List<ArchivoDto>>

    @POST("api/servicios/{id}/resena")
    suspend fun crearResena(@Path("id") id: Int, @Body body: CrearResenaRequest): Response<MensajeResponse>

    // ---------------- Tecnico ----------------
    @Multipart
    @POST("api/tecnicos/me/documentos")
    suspend fun subirDocumentos(@Part dni: MultipartBody.Part?, @Part constancia: MultipartBody.Part?): Response<UsuarioDto>

    // ---------------- Archivos (fotos protegidas con token) ----------------
    @GET("api/archivos/{id}")
    suspend fun descargarArchivo(@Path("id") id: Int): Response<ResponseBody>

    // ---------------- Administrador ----------------
    @GET("api/admin/tecnicos")
    suspend fun obtenerTecnicos(@Query("estado") estado: String? = null, @Query("tamano") tamano: Int = 100): Response<Pagina<TecnicoAdminDto>>

    @PATCH("api/admin/tecnicos/{id}/verificar")
    suspend fun verificarTecnico(@Path("id") id: Int, @Body body: VerificarTecnicoRequest): Response<Unit>

    @GET("api/admin/reportes/resumen")
    suspend fun obtenerReportes(): Response<ReporteDto>

    @GET("api/categorias")
    suspend fun listarCategorias(@Query("incluirInactivas") incluirInactivas: Boolean = false): Response<List<CategoriaDto>>

    @POST("api/categorias")
    suspend fun crearCategoria(@Body body: CategoriaDto): Response<CategoriaDto>

    @PUT("api/categorias/{id}")
    suspend fun actualizarCategoria(@Path("id") id: Int, @Body body: CategoriaDto): Response<CategoriaDto>

    @DELETE("api/categorias/{id}")
    suspend fun desactivarCategoria(@Path("id") id: Int): Response<Unit>
}
