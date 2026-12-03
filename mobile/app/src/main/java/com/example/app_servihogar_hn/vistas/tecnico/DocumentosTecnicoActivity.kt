package com.example.app_servihogar_hn.vistas.tecnico

import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.view.View
import android.widget.Button
import android.widget.ImageView
import android.widget.TextView
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import com.example.app_servihogar_hn.R
import android.widget.LinearLayout
import android.view.LayoutInflater
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.datos.model.UsuarioDto
import com.example.app_servihogar_hn.datos.repository.AuthRepository
import com.example.app_servihogar_hn.utilidades.Imagenes
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.vistas.comun.BaseViewModel
import com.example.app_servihogar_hn.vistas.solicitudes.ListaSolicitudesActivity
import okhttp3.MultipartBody

/** ViewModel de la verificacion del tecnico: sube DNI y constancia a POST /api/tecnicos/me/documentos. */
class TecnicoViewModel : BaseViewModel() {
    private val repo = AuthRepository()

    private val _usuario = MutableLiveData<UsuarioDto>()
    val usuario: LiveData<UsuarioDto> = _usuario

    fun refrescar() = ejecutar({ repo.perfil() }) { _usuario.value = it }

    fun subir(dni: MultipartBody.Part?, constancia: MultipartBody.Part?) {
        if (dni == null && constancia == null) return avisar("Elige al menos una foto")
        ejecutar({ repo.subirDocumentos(dni, constancia) }) {
            avisar("Documentos enviados. Te avisaremos cuando el administrador los revise.")
            _usuario.value = it
        }
    }
}

/** NUEVA pantalla: registro del tecnico con documentos de verificacion (DNI y constancia de oficio). */
class DocumentosTecnicoActivity : AppCompatActivity() {

    private val vm: TecnicoViewModel by viewModels()
    private var uriDni: Uri? = null
    private var uriConstancia: Uri? = null
    private var eligiendoDni = true

    // Selector de fotos del sistema (no necesita permiso de almacenamiento).
    private val selector = registerForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri ->
        if (uri == null) return@registerForActivityResult
        val destino = if (eligiendoDni) R.id.ivDni else R.id.ivConstancia
        if (eligiendoDni) uriDni = uri else uriConstancia = uri
        findViewById<ImageView>(destino).apply { setImageURI(uri); visibility = View.VISIBLE }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_documentos_tecnico)
        Ui.barra(this, "Verificación de técnico", "DNI y constancia de oficio")

        val btnSubir = findViewById<Button>(R.id.btnSubirDocumentos)
        val soloImagenes = PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly)

        findViewById<View>(R.id.btnElegirDni).setOnClickListener { eligiendoDni = true; selector.launch(soloImagenes) }
        findViewById<View>(R.id.btnElegirConstancia).setOnClickListener { eligiendoDni = false; selector.launch(soloImagenes) }
        findViewById<Button>(R.id.btnContinuar).setOnClickListener {
            startActivity(Intent(this, ListaSolicitudesActivity::class.java))
            finish()
        }

        btnSubir.setOnClickListener {
            val dni = uriDni?.let { Imagenes.prepararJpeg(this, it) }?.let { Imagenes.parte("dni", it, "dni.jpg") }
            val constancia = uriConstancia?.let { Imagenes.prepararJpeg(this, it) }?.let { Imagenes.parte("constancia", it, "constancia.jpg") }
            vm.subir(dni, constancia)
        }

        vm.usuario.observe(this) { mostrarEstado(it.estadoVerificacion, it.motivoRechazo, it.documentosCompletos) }
        vm.cargando.observe(this) { btnSubir.isEnabled = !it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }

        mostrarEstado(TokenManager.estadoVerificacion.orEmpty(), TokenManager.motivoRechazo, TokenManager.documentosCompletos)
        vm.refrescar()
    }

    private fun mostrarEstado(estado: String, motivo: String?, documentos: Boolean) {
        val tv = findViewById<TextView>(R.id.tvEstadoVerificacion)
        val (texto, color, fondo) = when {
            estado == "Aprobado" -> Triple("✓ Cuenta verificada. Ya puedes enviar ofertas.", R.color.exito, R.drawable.fondo_aviso_exito)
            estado == "Rechazado" -> Triple("Verificación rechazada: ${motivo ?: "sin motivo"}. Sube tus documentos de nuevo.", R.color.error, R.drawable.fondo_aviso_error)
            documentos -> Triple("Cuenta en revisión por el administrador", R.color.alerta, R.drawable.fondo_aviso_alerta)
            else -> Triple("Falta subir tus documentos", R.color.alerta, R.drawable.fondo_aviso_alerta)
        }
        tv.text = texto
        tv.setTextColor(Ui.color(this, color))
        tv.setBackgroundResource(fondo)

        // Lista de pasos con check (como en el diseno de referencia).
        val pasos = findViewById<LinearLayout>(R.id.contenedorPasos)
        pasos.removeAllViews()
        fun paso(nombre: String, listo: Boolean?, detalle: String) {
            val fila = LayoutInflater.from(this).inflate(R.layout.item_opcion, pasos, false)
            fila.findViewById<ImageView>(R.id.ivIcono).apply {
                setImageResource(if (listo == true) R.drawable.ic_check else R.drawable.ic_reloj)
                imageTintList = android.content.res.ColorStateList.valueOf(Ui.color(context,
                    when (listo) { true -> R.color.exito; false -> R.color.error; null -> R.color.alerta }))
            }
            fila.findViewById<TextView>(R.id.tvTexto).text = nombre
            fila.findViewById<TextView>(R.id.tvDetalle).apply { text = detalle; visibility = View.VISIBLE }
            fila.findViewById<View>(R.id.ivFlecha).visibility = View.GONE
            fila.isClickable = false
            pasos.addView(fila)
        }
        paso("Correo verificado", true, "Listo")
        paso("DNI y constancia", if (documentos) true else null, if (documentos) "Enviados" else "Pendiente de subir")
        paso("Aprobación del administrador",
            when (estado) { "Aprobado" -> true; "Rechazado" -> false; else -> null },
            when (estado) { "Aprobado" -> "Aprobado"; "Rechazado" -> "Rechazado"; else -> "En espera" })
        paso("Enviar ofertas", if (estado == "Aprobado") true else null,
            if (estado == "Aprobado") "Desbloqueado" else "Bloqueado hasta la aprobación")
    }
}
