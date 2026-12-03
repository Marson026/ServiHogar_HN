package com.example.app_servihogar_hn.vistas.perfil

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Bundle
import android.text.InputType
import android.view.LayoutInflater
import android.view.View
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.GridLayout
import android.widget.ImageButton
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat
import androidx.core.content.FileProvider
import androidx.lifecycle.lifecycleScope
import com.example.app_servihogar_hn.BuildConfig
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.ActualizarPerfilRequest
import com.example.app_servihogar_hn.datos.model.UsuarioDto
import com.example.app_servihogar_hn.utilidades.DateUtils
import com.example.app_servihogar_hn.utilidades.Imagenes
import com.example.app_servihogar_hn.utilidades.Textos
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.vistas.autenticacion.AuthViewModel
import com.example.app_servihogar_hn.vistas.autenticacion.LoginActivity
import com.example.app_servihogar_hn.vistas.comun.AvatarView
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.vistas.tecnico.DocumentosTecnicoActivity
import com.google.android.material.button.MaterialButton
import com.google.android.material.materialswitch.MaterialSwitch
import com.google.android.material.textfield.TextInputLayout
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.File

/**
 * "Mi perfil": foto o avatar, datos basicos, (tecnico) resumen, oficios y disponibilidad,
 * y opciones de cuenta: contrasena, documentos, privacidad, terminos, cerrar sesion y eliminar cuenta.
 */
class PerfilActivity : AppCompatActivity() {

    private val vm: PerfilViewModel by viewModels()
    private val authVm: AuthViewModel by viewModels()
    private var usuario: UsuarioDto? = null
    private var archivoCamara: File? = null
    private val esTecnico get() = TokenManager.rol == "Tecnico"

    private val camara = registerForActivityResult(ActivityResultContracts.TakePicture()) { ok ->
        val archivo = archivoCamara
        if (ok && archivo != null) prepararYSubir(Uri.fromFile(archivo), archivo)
    }
    private val galeria = registerForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri ->
        if (uri != null) prepararYSubir(uri, null)
    }
    private val permisoCamara = registerForActivityResult(ActivityResultContracts.RequestPermission()) { ok ->
        if (ok) abrirCamara() else Ui.aviso(this, "Sin permiso de cámara puedes elegir una foto de la galería.")
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_perfil)
        Ui.barra(this, "Mi perfil")

        findViewById<View>(R.id.panelResumen).visibility = if (esTecnico) View.VISIBLE else View.GONE
        findViewById<View>(R.id.panelProfesional).visibility = if (esTecnico) View.VISIBLE else View.GONE
        findViewById<TextView>(R.id.tvVersion).text = "ServiHogar HN · versión ${BuildConfig.VERSION_NAME}"

        findViewById<ImageButton>(R.id.btnCambiarFoto).setOnClickListener { elegirImagen() }
        findViewById<AvatarView>(R.id.avPerfil).setOnClickListener { elegirImagen() }
        findViewById<MaterialButton>(R.id.btnGuardarPerfil).setOnClickListener { guardar() }
        findViewById<MaterialButton>(R.id.btnVerPerfilPublico).setOnClickListener {
            startActivity(Intent(this, PerfilTecnicoActivity::class.java).putExtra(PerfilTecnicoActivity.EXTRA_ID, TokenManager.usuarioId))
        }
        findViewById<MaterialButton>(R.id.btnCerrarSesion).setOnClickListener { confirmarCerrarSesion() }
        findViewById<MaterialButton>(R.id.btnEliminarCuenta).setOnClickListener { confirmarEliminarCuenta() }

        val swDisponible = findViewById<MaterialSwitch>(R.id.swDisponible)
        swDisponible.setOnCheckedChangeListener { boton, marcado ->
            val u = usuario ?: return@setOnCheckedChangeListener
            if (boton.isPressed && marcado != u.disponible) vm.cambiarDisponible(u, marcado)
        }

        vm.usuario.observe(this) { mostrar(it) }
        vm.resumen.observe(this) { r ->
            metrica(R.id.metricaTrabajos, r.trabajosFinalizados.toString(), "Trabajos")
            metrica(R.id.metricaCalificacion, r.calificacion?.let { "★ %.1f".format(it) } ?: "—",
                if (r.totalResenas == 1) "1 reseña" else "${r.totalResenas} reseñas")
            metrica(R.id.metricaGanancias, "L %,.0f".format(r.gananciasEstimadas), "Ganancias estimadas")
        }
        vm.cargando.observe(this) { findViewById<MaterialButton>(R.id.btnGuardarPerfil).isEnabled = !it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        authVm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }

        vm.cargar(esTecnico)
    }

    private fun mostrar(u: UsuarioDto) {
        usuario = u
        findViewById<AvatarView>(R.id.avPerfil).mostrar(u.nombre, u.avatar, u.fotoPerfilId, verificado = TokenManager.esTecnicoAprobado())
        findViewById<TextView>(R.id.tvNombrePerfil).text = u.nombre
        val tvRol = findViewById<TextView>(R.id.tvRolPerfil)
        if (u.rol == "Tecnico" && u.estadoVerificacion == "Aprobado")
            Ui.chip(tvRol, "Técnico verificado", R.color.exito, R.color.exito_fondo)
        else Ui.chip(tvRol, Textos.rol(u.rol), R.color.marca, R.color.marca_fondo)
        findViewById<TextView>(R.id.tvMiembroDesde).text =
            u.fechaRegistro?.let { "Miembro desde ${DateUtils.formatear(it).substringBefore(" ")}" } ?: ""

        findViewById<EditText>(R.id.etNombre).setText(u.nombre)
        findViewById<EditText>(R.id.etCorreo).setText(u.correo)
        findViewById<EditText>(R.id.etTelefono).setText(u.telefono.orEmpty())
        findViewById<EditText>(R.id.etDireccion).setText(u.direccion.orEmpty())
        findViewById<EditText>(R.id.etEspecialidad).setText(u.especialidad.orEmpty())
        findViewById<EditText>(R.id.etSobreMi).setText(u.sobreMi.orEmpty())
        findViewById<MaterialSwitch>(R.id.swDisponible).isChecked = u.disponible
        dibujarOpciones(u)
    }

    private fun metrica(id: Int, valor: String, etiqueta: String) {
        val v = findViewById<View>(id)
        v.findViewById<TextView>(R.id.tvValor).text = valor
        v.findViewById<TextView>(R.id.tvEtiqueta).text = etiqueta
    }

    private fun guardar() {
        val texto = { id: Int -> findViewById<EditText>(id).text.toString().trim() }
        vm.guardar(ActualizarPerfilRequest(
            nombre = texto(R.id.etNombre),
            telefono = texto(R.id.etTelefono).ifBlank { null },
            direccion = texto(R.id.etDireccion).ifBlank { null },
            avatar = usuario?.avatar,
            especialidad = if (esTecnico) texto(R.id.etEspecialidad).ifBlank { null } else null,
            sobreMi = if (esTecnico) texto(R.id.etSobreMi).ifBlank { null } else null,
            disponible = if (esTecnico) findViewById<MaterialSwitch>(R.id.swDisponible).isChecked else null
        ))
    }

    // ------------------------------------------------------------------ Opciones de cuenta

    private fun dibujarOpciones(u: UsuarioDto) {
        val lista = findViewById<LinearLayout>(R.id.listaOpciones)
        lista.removeAllViews()
        fun opcion(icono: Int, texto: String, detalle: String? = null, flecha: Boolean = true, accion: (() -> Unit)? = null) {
            val fila = LayoutInflater.from(this).inflate(R.layout.item_opcion, lista, false)
            fila.findViewById<ImageView>(R.id.ivIcono).setImageResource(icono)
            fila.findViewById<TextView>(R.id.tvTexto).text = texto
            fila.findViewById<TextView>(R.id.tvDetalle).apply { text = detalle; visibility = if (detalle == null) View.GONE else View.VISIBLE }
            fila.findViewById<View>(R.id.ivFlecha).visibility = if (flecha) View.VISIBLE else View.GONE
            if (accion != null) fila.setOnClickListener { accion() } else fila.isClickable = false
            lista.addView(fila)
        }
        opcion(R.drawable.ic_escudo, "Inicio con Google",
            if (u.vinculadoGoogle) "Vinculado con tu cuenta de Google" else "No vinculado", flecha = false)
        opcion(R.drawable.ic_candado, if (u.tienePassword) "Cambiar contraseña" else "Crear una contraseña",
            if (u.tienePassword) null else "Tu cuenta solo usa Google") { dialogoPassword(u.tienePassword) }
        if (esTecnico) opcion(R.drawable.ic_documento, "Mis documentos", "DNI y constancia de oficio") {
            startActivity(Intent(this, DocumentosTecnicoActivity::class.java))
        }
        opcion(R.drawable.ic_escudo, "Política de privacidad") { abrirWeb("privacidad.html") }
        opcion(R.drawable.ic_documento, "Términos de servicio") { abrirWeb("terminos.html") }
    }

    private fun abrirWeb(pagina: String) {
        try { startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(BuildConfig.API_BASE_URL + pagina))) }
        catch (e: Exception) { Ui.aviso(this, "No hay un navegador para abrir la página") }
    }

    private fun campoPassword(hint: String): Pair<TextInputLayout, EditText> {
        val capa = TextInputLayout(this, null, com.google.android.material.R.attr.textInputOutlinedStyle).apply {
            this.hint = hint
            endIconMode = TextInputLayout.END_ICON_PASSWORD_TOGGLE
            layoutParams = LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT)
                .apply { topMargin = Ui.dp(this@PerfilActivity, 10f) }
        }
        val campo = com.google.android.material.textfield.TextInputEditText(capa.context).apply {
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD
        }
        capa.addView(campo)
        return capa to campo
    }

    private fun dialogoPassword(tienePassword: Boolean) {
        val contenedor = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(Ui.dp(this@PerfilActivity, 20f), Ui.dp(this@PerfilActivity, 4f), Ui.dp(this@PerfilActivity, 20f), 0)
        }
        val (capaActual, actual) = campoPassword("Contraseña actual")
        val (capaNueva, nueva) = campoPassword("Nueva contraseña")
        val (capaConfirmar, confirmar) = campoPassword("Confirmar nueva contraseña")
        if (tienePassword) contenedor.addView(capaActual)
        contenedor.addView(capaNueva)
        contenedor.addView(capaConfirmar)

        val dialogo = AlertDialog.Builder(this)
            .setTitle(if (tienePassword) "Cambiar contraseña" else "Crear contraseña")
            .setView(contenedor)
            .setPositiveButton("Guardar", null)
            .setNegativeButton("Cancelar", null)
            .show()
        dialogo.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener {
            if (tienePassword && actual.text.isNullOrBlank()) { capaActual.error = "Escribe tu contraseña actual"; return@setOnClickListener }
            vm.cambiarPassword(actual.text?.toString()?.takeIf { tienePassword }, nueva.text.toString(), confirmar.text.toString())
        }
        vm.passwordCambiada.observe(this) { if (it.consumir() == true) dialogo.dismiss() }
    }

    private fun confirmarCerrarSesion() {
        AlertDialog.Builder(this)
            .setTitle("Cerrar sesión")
            .setMessage("¿Quieres cerrar tu sesión en este teléfono?")
            .setPositiveButton("Cerrar sesión") { _, _ -> authVm.logout { irAlLogin() } }
            .setNegativeButton("Cancelar", null)
            .show()
    }

    /** Pide la contrasena (si la cuenta tiene) y elimina la cuenta con DELETE /api/auth/me. */
    private fun confirmarEliminarCuenta() {
        val (capa, etPassword) = campoPassword("Contraseña actual")
        val contenedor = FrameLayout(this).apply {
            setPadding(Ui.dp(this@PerfilActivity, 20f), 0, Ui.dp(this@PerfilActivity, 20f), 0)
            if (TokenManager.tienePassword) addView(capa)
        }
        AlertDialog.Builder(this)
            .setTitle("Eliminar mi cuenta")
            .setMessage("Se borrarán tu nombre, correo, contraseña, foto y documentos. Tus solicitudes pendientes se cancelarán. Esta acción no se puede deshacer.")
            .setView(contenedor)
            .setPositiveButton("Eliminar") { _, _ ->
                authVm.eliminarCuenta(etPassword.text.toString().takeIf { TokenManager.tienePassword }) { irAlLogin() }
            }
            .setNegativeButton("Cancelar", null)
            .show()
    }

    private fun irAlLogin() {
        startActivity(Intent(this, LoginActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK))
        finish()
    }

    // ------------------------------------------------------------------ Foto o avatar

    private fun elegirImagen() {
        val u = usuario ?: return
        val opciones = mutableListOf("Tomar foto", "Elegir de la galería", "Elegir un avatar")
        if (u.fotoPerfilId != null) opciones += "Quitar foto"
        AlertDialog.Builder(this)
            .setTitle("Tu imagen de perfil")
            .setItems(opciones.toTypedArray()) { _, i ->
                when (opciones[i]) {
                    "Tomar foto" -> if (ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED)
                        abrirCamara() else permisoCamara.launch(Manifest.permission.CAMERA)
                    "Elegir de la galería" -> galeria.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly))
                    "Elegir un avatar" -> dialogoAvatares(u)
                    "Quitar foto" -> vm.quitarFoto()
                }
            }
            .show()
    }

    private fun dialogoAvatares(u: UsuarioDto) {
        val grid = GridLayout(this).apply {
            columnCount = 4
            val p = Ui.dp(this@PerfilActivity, 16f)
            setPadding(p, p, p, 0)
        }
        lateinit var dialogo: AlertDialog
        AvatarView.AVATARES.forEach { clave ->
            val lado = Ui.dp(this, 60f)
            val av = AvatarView(this).apply {
                mostrar(u.nombre, clave, null)
                contentDescription = "Avatar $clave"
                layoutParams = GridLayout.LayoutParams().apply {
                    width = lado; height = lado
                    val m = Ui.dp(this@PerfilActivity, 6f); setMargins(m, m, m, m)
                }
                if (clave == u.avatar && u.fotoPerfilId == null) {
                    Ui.redondear(this, R.color.marca_fondo, 30f, R.color.marca)
                    setPadding(Ui.dp(context, 3f), Ui.dp(context, 3f), Ui.dp(context, 3f), Ui.dp(context, 3f))
                }
                setOnClickListener { vm.elegirAvatar(u, clave); dialogo.dismiss() }
            }
            grid.addView(av)
        }
        dialogo = AlertDialog.Builder(this).setTitle("Elige tu avatar").setView(grid).setNegativeButton("Cancelar", null).show()
    }

    private fun abrirCamara() {
        val archivo = File(cacheDir, "perfil_${System.currentTimeMillis()}.jpg")
        archivoCamara = archivo
        camara.launch(FileProvider.getUriForFile(this, "$packageName.fileprovider", archivo))
    }

    private fun prepararYSubir(uri: Uri, borrar: File?) {
        lifecycleScope.launch {
            val bytes = withContext(Dispatchers.IO) { Imagenes.prepararJpeg(this@PerfilActivity, uri).also { borrar?.delete() } }
            if (bytes == null) return@launch Ui.aviso(this@PerfilActivity, "No se pudo leer esa foto")
            vm.subirFoto(bytes)
        }
    }
}
