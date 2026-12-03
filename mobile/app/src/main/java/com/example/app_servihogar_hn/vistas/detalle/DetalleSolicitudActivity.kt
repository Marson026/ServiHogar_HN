package com.example.app_servihogar_hn.vistas.detalle

import androidx.lifecycle.repeatOnLifecycle
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.text.InputFilter
import android.text.InputType
import android.view.Gravity
import android.view.LayoutInflater
import android.view.View
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.NumberPicker
import android.widget.TextView
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.FileProvider
import androidx.lifecycle.lifecycleScope
import androidx.swiperefreshlayout.widget.SwipeRefreshLayout
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.ArchivoDto
import com.example.app_servihogar_hn.datos.model.Estados
import com.example.app_servihogar_hn.datos.model.OfertaDto
import com.example.app_servihogar_hn.datos.model.SolicitudDetalle
import com.example.app_servihogar_hn.utilidades.CargadorImagenes
import com.example.app_servihogar_hn.utilidades.Comprobante
import com.example.app_servihogar_hn.utilidades.DateUtils
import com.example.app_servihogar_hn.utilidades.Imagenes
import com.example.app_servihogar_hn.utilidades.Textos
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.utilidades.Ubicacion
import com.example.app_servihogar_hn.vistas.comun.AvatarView
import com.example.app_servihogar_hn.vistas.comun.Dialogos
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.vistas.perfil.PerfilTecnicoActivity
import com.google.android.material.bottomsheet.BottomSheetDialog
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.File

/**
 * Detalle de una solicitud. Segun el rol y el estado muestra las acciones permitidas:
 *  Cliente: comparar y aceptar ofertas, ver el perfil del tecnico, chat, calificar, cancelar.
 *  Tecnico: ofertar (si esta verificado), avanzar estado (con confirmacion), subir evidencia con notas, chat.
 *  Todos: compartir el servicio y descargar el comprobante PDF cuando termina.
 * Las reglas finales las valida la API; aqui solo se muestran/ocultan botones.
 */
class DetalleSolicitudActivity : AppCompatActivity() {

    private val vm: DetalleViewModel by viewModels()
    private var solicitudId = 0
    private var detalle: SolicitudDetalle? = null
    private var archivoEvidencia: File? = null

    private val camaraEvidencia = registerForActivityResult(ActivityResultContracts.TakePicture()) { ok ->
        val archivo = archivoEvidencia
        if (ok && archivo != null) prepararEvidencia(Uri.fromFile(archivo), archivo)
    }
    private val galeriaEvidencia = registerForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri ->
        if (uri != null) prepararEvidencia(uri, null)
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_detalle_solicitud)
        solicitudId = intent.getIntExtra("solicitudId", 0)
        Ui.barra(this, "Solicitud #$solicitudId")

        val swipe = findViewById<SwipeRefreshLayout>(R.id.swipe)
        swipe.setColorSchemeColors(Ui.color(this, R.color.marca))
        swipe.setProgressBackgroundColorSchemeColor(Ui.color(this, R.color.superficie))
        swipe.setOnRefreshListener { vm.cargar(solicitudId) }

        vm.detalle.observe(this) { mostrar(it) }
        vm.cargando.observe(this) { swipe.isRefreshing = it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }

        // Nuevas ofertas y cambios de estado aparecen solos: cada 20 s mientras se ve la pantalla
        // y al instante si llega una notificacion de esta solicitud.
        lifecycleScope.launch {
            repeatOnLifecycle(androidx.lifecycle.Lifecycle.State.STARTED) {
                while (true) {
                    kotlinx.coroutines.delay(20_000)
                    vm.cargar(solicitudId, silencioso = true)
                }
            }
        }
        com.example.app_servihogar_hn.utilidades.EventosApp.cambio.observe(this) { evento ->
            val id = evento.peek()
            if (id == null || id == solicitudId) vm.cargar(solicitudId, silencioso = true)
        }
    }

    override fun onResume() {
        super.onResume()
        vm.cargar(solicitudId) // al volver del chat, de calificar o de una notificacion se ve el estado actual
    }

    private fun mostrar(d: SolicitudDetalle) {
        detalle = d
        Ui.barra(this, Ui.nombreCategoria(d.categoria), "Solicitud #${d.id}")
        findViewById<ImageView>(R.id.ivCategoria).setImageResource(Ui.iconoCategoria(d.categoria))
        findViewById<TextView>(R.id.tvCategoria).text = Ui.nombreCategoria(d.categoria)
        findViewById<TextView>(R.id.tvFecha).text = "Creada el ${DateUtils.formatear(d.fechaCreacion)}"
        findViewById<TextView>(R.id.tvDescripcion).text = d.descripcion
        Ui.chipEstado(findViewById(R.id.tvEstado), d.estado)

        mostrarPersona(d)
        findViewById<MaterialButton>(R.id.btnVerMapa).apply {
            visibility = if (d.latitud != null && d.longitud != null) View.VISIBLE else View.GONE
            setOnClickListener { Ubicacion.abrirMapa(this@DetalleSolicitudActivity, d.latitud!!, d.longitud!!) }
        }

        dibujarLineaDeTiempo(d)
        mostrarFotos(R.id.contenedorFotos, R.id.tvTituloFotos, d.fotos)
        mostrarFotos(R.id.contenedorEvidencias, R.id.tvTituloEvidencias, d.evidencias)
        findViewById<TextView>(R.id.tvNotasTecnico).apply {
            text = d.notasTecnico?.let { "Notas del técnico: $it" }
            visibility = if (d.notasTecnico.isNullOrBlank()) View.GONE else View.VISIBLE
        }
        findViewById<TextView>(R.id.tvResena).apply {
            visibility = if (d.resena != null) View.VISIBLE else View.GONE
            d.resena?.let {
                text = "Calificación: ${"★".repeat(it.calificacion)}${"☆".repeat(5 - it.calificacion)}" +
                    if (it.comentario.isNotBlank()) "\n“${it.comentario}”" else ""
            }
        }

        mostrarAvisos(d)
        mostrarOfertas(d)
        configurarAcciones(d)
    }

    // ------------------------------------------------------------------ Avisos

    /** Tarjetas de aviso segun el momento del servicio (cancelada, vencida, retiro, conformidad, ventana de 48 h). */
    private fun mostrarAvisos(d: SolicitudDetalle) {
        val contenedor = findViewById<LinearLayout>(R.id.contenedorAvisos)
        contenedor.removeAllViews()
        val rol = TokenManager.rol
        val soyCliente = rol == "Cliente"
        val soyParte = soyCliente || d.tecnicoId == TokenManager.usuarioId || rol == "Admin"

        when {
            d.estado == Estados.CANCELADA && d.vencida -> aviso(contenedor, "Esta solicitud venció",
                "Pasaron 7 días sin elegir técnico." + if (soyCliente) " Puedes volver a publicarla con un toque." else "",
                R.color.alerta, R.color.alerta_fondo)
            d.estado == Estados.CANCELADA -> aviso(contenedor, "Solicitud cancelada",
                d.motivoCancelacion?.let { "Motivo: $it" } ?: "Sin motivo registrado.", R.color.error, R.color.error_fondo)
        }

        // El tecnico anterior se retiro y la solicitud volvio a estar disponible.
        val ultimo = d.historial.lastOrNull()
        if (d.estado == Estados.PENDIENTE && ultimo?.estado == Estados.PENDIENTE && ultimo.motivo?.startsWith("El tecnico") == true) {
            aviso(contenedor, "El técnico anterior no podrá asistir",
                ultimo.motivo.substringAfter(": ").let { "Motivo: $it." } +
                    if (soyCliente) " Elige otra oferta o espera nuevas." else "", R.color.alerta, R.color.alerta_fondo)
        }

        if (d.estado == Estados.FINALIZADA) {
            // Cliente: "¿El trabajo quedo bien?"
            if (soyCliente && d.conformidad == null) {
                val tarjeta = aviso(contenedor, "¿El trabajo quedó bien?",
                    "Confírmalo para cerrar el servicio. Si algo falló, repórtalo: el técnico y soporte lo verán y el chat sigue abierto 48 h.",
                    R.color.marca, R.color.marca_fondo)
                val fila = LinearLayout(this).apply {
                    orientation = LinearLayout.HORIZONTAL
                    setPadding(0, Ui.dp(context, 10f), 0, 0)
                }
                fun boton(texto: String, estilo: Int, accion: () -> Unit) = MaterialButton(this, null, estilo).apply {
                    text = texto
                    setOnClickListener { accion() }
                    layoutParams = LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f)
                        .apply { marginEnd = Ui.dp(context, 6f) }
                }
                fila.addView(boton("Sí, quedó bien", com.google.android.material.R.attr.materialButtonStyle) {
                    vm.conformidad(true) {
                        if (d.resena == null) startActivity(Intent(this, CalificarActivity::class.java).putExtra("solicitudId", solicitudId))
                    }
                })
                fila.addView(boton("Reportar problema", com.google.android.material.R.attr.materialButtonOutlinedStyle) {
                    Dialogos.pedirTexto(this, "Reportar un problema", "Cuéntanos qué falló. Avisaremos al técnico y a soporte.",
                        "¿Qué pasó?", 10, 500, "Enviar reporte") { vm.conformidad(false, it) }
                })
                tarjeta.addView(fila)
            }
            if (d.conformidad == "Problema" && soyParte) {
                aviso(contenedor, "Problema reportado por el cliente", d.problemaReportado.orEmpty(), R.color.error, R.color.error_fondo)
            } else if (d.conformidad == "Conforme" && soyParte) {
                aviso(contenedor, "✓ El cliente confirmó que el trabajo quedó bien", "", R.color.exito, R.color.exito_fondo)
            }
            // Ventana de 48 h para el chat y las evidencias.
            d.fechaCierre?.let { cierre ->
                val texto = if (d.puedeChatear || d.puedeSubirEvidencias)
                    "El chat" + (if (d.tecnicoId == TokenManager.usuarioId) " y las fotos del trabajo" else "") +
                        " siguen disponibles hasta el ${DateUtils.formatear(cierre)}."
                else "El chat y las evidencias se cerraron el ${DateUtils.formatear(cierre)}."
                if (soyParte) aviso(contenedor, "", texto, R.color.texto_sec, R.color.superficie_alt)
            }
        }
        contenedor.visibility = if (contenedor.childCount > 0) View.VISIBLE else View.GONE
    }

    /** Tarjeta de aviso con titulo (opcional) y texto; devuelve su contenido para agregar botones. */
    private fun aviso(contenedor: LinearLayout, titulo: String, texto: String, colorTexto: Int, colorFondo: Int): LinearLayout {
        val interior = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(Ui.dp(context, 16f), Ui.dp(context, 14f), Ui.dp(context, 16f), Ui.dp(context, 14f))
        }
        if (titulo.isNotBlank()) interior.addView(TextView(this).apply {
            text = titulo
            textSize = 15f
            setTypeface(typeface, android.graphics.Typeface.BOLD)
            setTextColor(Ui.color(context, colorTexto))
        })
        if (texto.isNotBlank()) interior.addView(TextView(this).apply {
            text = texto
            textSize = 14f
            setTextColor(Ui.color(context, if (colorTexto == R.color.texto_sec) R.color.texto_sec else R.color.texto))
            setPadding(0, if (titulo.isNotBlank()) Ui.dp(context, 4f) else 0, 0, 0)
        })
        val tarjeta = MaterialCardView(this).apply {
            radius = Ui.dp(context, 16f).toFloat()
            strokeWidth = 0
            setCardBackgroundColor(Ui.color(context, colorFondo))
            layoutParams = LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT)
                .apply { topMargin = Ui.dp(context, 12f) }
            addView(interior)
        }
        contenedor.addView(tarjeta)
        return interior
    }

    /** Con quien se coordina: el tecnico (para el cliente y el admin) o el cliente (para el tecnico). */
    private fun mostrarPersona(d: SolicitudDetalle) {
        val fila = findViewById<View>(R.id.filaPersona)
        val soyTecnico = TokenManager.rol == "Tecnico"
        val nombre = if (soyTecnico) d.nombreCliente else d.nombreTecnico
        if (nombre == null) { fila.visibility = View.GONE; return }
        fila.visibility = View.VISIBLE
        findViewById<AvatarView>(R.id.avPersona).mostrar(
            nombre,
            if (soyTecnico) d.avatarCliente else d.avatarTecnico,
            if (soyTecnico) d.fotoClienteId else d.fotoTecnicoId,
            verificado = !soyTecnico
        )
        findViewById<TextView>(R.id.tvPersonaNombre).text = nombre
        findViewById<TextView>(R.id.tvPersonaRol).text = if (soyTecnico) "Cliente" else "Técnico asignado · verificado"
        findViewById<MaterialButton>(R.id.btnVerPerfil).apply {
            visibility = if (!soyTecnico && d.tecnicoId != null) View.VISIBLE else View.GONE
            setOnClickListener { abrirPerfilTecnico(d.tecnicoId!!) }
        }
    }

    /** Linea de tiempo vertical: Pendiente -> Aceptada -> En camino -> En proceso -> Finalizada. */
    private fun dibujarLineaDeTiempo(d: SolicitudDetalle) {
        val contenedor = findViewById<LinearLayout>(R.id.contenedorLinea)
        contenedor.removeAllViews()
        val pasos = listOf(
            Estados.PENDIENTE to "Solicitud publicada",
            Estados.ACEPTADA to "Oferta aceptada",
            Estados.EN_CAMINO to "Técnico en camino",
            Estados.EN_PROCESO to "Trabajo en proceso",
            Estados.FINALIZADA to "Servicio finalizado"
        )
        val fechas = d.historial.associate { it.estado to it.fecha }
        val actual = pasos.indexOfFirst { it.first == d.estado }
        val cancelada = d.estado == Estados.CANCELADA

        pasos.forEachIndexed { i, (estado, texto) ->
            val hecho = fechas.containsKey(estado) || (actual >= 0 && i <= actual)
            val esActual = i == actual && d.estado != Estados.FINALIZADA
            contenedor.addView(filaPaso(texto, fechas[estado], hecho, esActual, ultimo = i == pasos.lastIndex && !cancelada))
        }
        if (cancelada) contenedor.addView(filaPaso(if (d.vencida) "Venció sin elegir técnico" else "Solicitud cancelada",
            fechas[Estados.CANCELADA], hecho = true, esActual = false, ultimo = true, error = true))
    }

    private fun filaPaso(texto: String, fecha: String?, hecho: Boolean, esActual: Boolean, ultimo: Boolean, error: Boolean = false): View {
        val fila = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        val columna = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            layoutParams = LinearLayout.LayoutParams(Ui.dp(context, 24f), LinearLayout.LayoutParams.MATCH_PARENT)
        }
        val punto = View(this).apply {
            val lado = Ui.dp(context, if (esActual) 18f else 14f)
            layoutParams = LinearLayout.LayoutParams(lado, lado)
            val color = when { error -> R.color.error; esActual -> R.color.accion; hecho -> R.color.exito; else -> R.color.borde }
            Ui.redondear(this, color, 10f)
        }
        columna.addView(punto)
        if (!ultimo) columna.addView(View(this).apply {
            layoutParams = LinearLayout.LayoutParams(Ui.dp(context, 2f), Ui.dp(context, 28f))
            setBackgroundColor(Ui.color(context, if (hecho && !esActual) R.color.exito else R.color.borde))
        })
        fila.addView(columna)
        fila.addView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(Ui.dp(context, 12f), 0, 0, Ui.dp(context, 8f))
            addView(TextView(context).apply {
                text = texto
                textSize = 15f
                setTextColor(Ui.color(context, when { error -> R.color.error; hecho || esActual -> R.color.texto; else -> R.color.texto_sec }))
                if (esActual) setTypeface(typeface, android.graphics.Typeface.BOLD)
            })
            if (fecha != null) addView(TextView(context).apply {
                this.text = DateUtils.formatear(fecha)
                textSize = 12f
                setTextColor(Ui.color(context, R.color.texto_sec))
            }) else if (esActual) addView(TextView(context).apply {
                this.text = "Ahora"
                textSize = 12f
                setTextColor(Ui.color(context, R.color.accion))
            })
        })
        return fila
    }

    /** Las fotos se descargan de GET /api/archivos/{id} con el token (son privadas). */
    private fun mostrarFotos(contenedorId: Int, tituloId: Int, archivos: List<ArchivoDto>) {
        val contenedor = findViewById<LinearLayout>(contenedorId)
        findViewById<TextView>(tituloId).visibility = if (archivos.isEmpty()) View.GONE else View.VISIBLE
        contenedor.visibility = if (archivos.isEmpty()) View.GONE else View.VISIBLE
        contenedor.removeAllViews()
        val lado = Ui.dp(this, 120f)
        archivos.forEach { archivo ->
            val tarjeta = MaterialCardView(this).apply {
                layoutParams = LinearLayout.LayoutParams(lado, lado).apply { marginEnd = Ui.dp(context, 10f); topMargin = Ui.dp(context, 8f) }
                radius = Ui.dp(context, 14f).toFloat()
                strokeWidth = 0
            }
            val imagen = ImageView(this).apply {
                scaleType = ImageView.ScaleType.CENTER_CROP
                setBackgroundColor(Ui.color(context, R.color.superficie_alt))
                contentDescription = "Foto. Toca para verla en grande"
            }
            tarjeta.addView(imagen)
            tarjeta.setOnClickListener {
                startActivity(Intent(this, FullScreenImageActivity::class.java).putExtra(FullScreenImageActivity.EXTRA_ARCHIVO_ID, archivo.id))
            }
            contenedor.addView(tarjeta)
            CargadorImagenes.cargar(lifecycleScope, archivo.id, imagen)
        }
    }

    // ------------------------------------------------------------------ Ofertas

    private fun mostrarOfertas(d: SolicitudDetalle) {
        val contenedor = findViewById<LinearLayout>(R.id.contenedorOfertas)
        contenedor.removeAllViews()
        val titulo = findViewById<TextView>(R.id.tvTituloOfertas)
        // Una vez aceptada, el tecnico ya aparece arriba: solo se listan si sigue pendiente o si es admin.
        val mostrar = d.estado == Estados.PENDIENTE || TokenManager.rol == "Admin"
        titulo.visibility = if (mostrar) View.VISIBLE else View.GONE
        if (!mostrar) return
        titulo.text = when (d.ofertas.size) {
            0 -> "Ofertas · todavía ninguna"
            1 -> "Ofertas de técnicos verificados (1)"
            else -> "Compara las ofertas (${d.ofertas.size})"
        }
        if (d.ofertas.isEmpty() && TokenManager.rol == "Cliente") {
            contenedor.addView(TextView(this).apply {
                text = "Los técnicos cercanos verán tu solicitud. Te avisaremos cuando llegue una oferta."
                setTextColor(Ui.color(context, R.color.texto_sec))
                textSize = 14f
            })
        }

        // La aceptada primero, luego de la mas barata a la mas cara.
        val ordenadas = d.ofertas.sortedWith(compareByDescending<OfertaDto> { it.aceptada }.thenBy { it.precio })
        val masBarata = d.ofertas.minByOrNull { it.precio }?.id.takeIf { d.ofertas.size > 1 }
        val mejorCalificada = d.ofertas.filter { it.calificacionTecnico != null }
            .maxByOrNull { it.calificacionTecnico!! }?.id.takeIf { d.ofertas.size > 1 }

        ordenadas.forEach { oferta ->
            val vista = LayoutInflater.from(this).inflate(R.layout.item_oferta, contenedor, false)
            vista.findViewById<AvatarView>(R.id.avTecnico).mostrar(oferta.nombreTecnico, oferta.avatarTecnico, oferta.fotoTecnicoId, verificado = true)
            vista.findViewById<TextView>(R.id.tvTecnico).text = oferta.nombreTecnico
            vista.findViewById<TextView>(R.id.tvCalificacion).text = oferta.calificacionTecnico?.let {
                "★ %.1f · %d %s".format(it, oferta.totalResenasTecnico, if (oferta.totalResenasTecnico == 1) "reseña" else "reseñas")
            } ?: "Nuevo · sin reseñas todavía"
            vista.findViewById<TextView>(R.id.tvEspecialidad).apply {
                text = oferta.especialidadTecnico
                visibility = if (oferta.especialidadTecnico.isNullOrBlank()) View.GONE else View.VISIBLE
            }
            vista.findViewById<TextView>(R.id.tvPrecio).text = "L %.2f".format(oferta.precio)
            vista.findViewById<TextView>(R.id.tvTiempo).text = Textos.duracion(oferta.tiempoEstimado)

            val etiquetas = vista.findViewById<LinearLayout>(R.id.filaEtiquetas)
            fun etiqueta(texto: String, color: Int, fondo: Int) = etiquetas.addView(TextView(this).apply {
                Ui.chip(this, texto, color, fondo)
                layoutParams = LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT)
                    .apply { marginEnd = Ui.dp(context, 6f) }
            })
            if (oferta.aceptada) etiqueta("✓ Aceptada", R.color.exito, R.color.exito_fondo)
            if (oferta.id == masBarata) etiqueta("Más barata", R.color.exito, R.color.exito_fondo)
            if (oferta.id == mejorCalificada) etiqueta("★ Mejor calificada", R.color.alerta, R.color.alerta_fondo)
            etiquetas.visibility = if (etiquetas.childCount == 0) View.GONE else View.VISIBLE
            if (oferta.id == masBarata || oferta.aceptada) {
                (vista as MaterialCardView).strokeColor = Ui.color(this, R.color.exito)
                vista.strokeWidth = Ui.dp(this, 2f)
            }

            vista.findViewById<View>(R.id.filaTecnico).setOnClickListener { abrirPerfilTecnico(oferta.tecnicoId) }

            val btnAceptar = vista.findViewById<MaterialButton>(R.id.btnAceptarOferta)
            val puedeAceptar = TokenManager.rol == "Cliente" && d.estado == Estados.PENDIENTE
            btnAceptar.visibility = if (puedeAceptar) View.VISIBLE else View.GONE
            btnAceptar.text = "Aceptar a ${oferta.nombreTecnico.substringBefore(" ")}"
            btnAceptar.setOnClickListener {
                AlertDialog.Builder(this)
                    .setTitle("Aceptar oferta")
                    .setMessage("¿Contratar a ${oferta.nombreTecnico} por L %.2f? Las demás ofertas se descartarán.".format(oferta.precio))
                    .setPositiveButton("Aceptar") { _, _ -> vm.aceptarOferta(oferta.id) }
                    .setNegativeButton("Cancelar", null)
                    .show()
            }
            contenedor.addView(vista)
        }
    }

    private fun abrirPerfilTecnico(id: Int) {
        startActivity(Intent(this, PerfilTecnicoActivity::class.java).putExtra(PerfilTecnicoActivity.EXTRA_ID, id))
    }

    // ------------------------------------------------------------------ Acciones

    private fun configurarAcciones(d: SolicitudDetalle) {
        val rol = TokenManager.rol
        val soyTecnicoAsignado = rol == "Tecnico" && d.tecnicoId == TokenManager.usuarioId
        val yaOferte = d.ofertas.any { it.tecnicoId == TokenManager.usuarioId }

        fun boton(id: Int, visible: Boolean, accion: () -> Unit) = findViewById<MaterialButton>(id).apply {
            visibility = if (visible) View.VISIBLE else View.GONE
            setOnClickListener { accion() }
        }

        boton(R.id.btnOfertar, rol == "Tecnico" && d.estado == Estados.PENDIENTE && !yaOferte) {
            if (TokenManager.esTecnicoAprobado()) mostrarHojaOferta(d)
            else Ui.aviso(this, "Tu cuenta aún no está verificada. No puedes ofertar todavía.")
        }.text = if (d.cantidadOfertas > 0 && rol == "Tecnico")
            "Enviar mi oferta · ${d.cantidadOfertas} ${if (d.cantidadOfertas == 1) "oferta" else "ofertas"} ya" else "Enviar mi oferta"

        // Tecnico con oferta pendiente: puede corregirla o retirarla mientras el cliente no elija.
        val miOferta = d.ofertas.firstOrNull { it.tecnicoId == TokenManager.usuarioId && !it.aceptada }
        findViewById<View>(R.id.filaMiOferta).visibility =
            if (rol == "Tecnico" && d.estado == Estados.PENDIENTE && miOferta != null) View.VISIBLE else View.GONE
        if (miOferta != null) {
            findViewById<MaterialButton>(R.id.btnEditarOferta).setOnClickListener { mostrarHojaOferta(d, miOferta) }
            findViewById<MaterialButton>(R.id.btnRetirarOferta).setOnClickListener {
                AlertDialog.Builder(this)
                    .setTitle("Retirar tu oferta")
                    .setMessage("El cliente ya no la verá. Puedes volver a ofertar mientras la solicitud siga abierta.")
                    .setPositiveButton("Retirar") { _, _ -> vm.retirarOferta(miOferta.id) }
                    .setNegativeButton("Volver", null)
                    .show()
            }
        }

        boton(R.id.btnRepublicar, rol == "Cliente" && d.estado == Estados.CANCELADA && d.vencida) {
            AlertDialog.Builder(this)
                .setTitle("Volver a publicar")
                .setMessage("La solicitud quedará abierta otros 7 días. Las ofertas anteriores se descartan.")
                .setPositiveButton("Publicar") { _, _ -> vm.republicar() }
                .setNegativeButton("Volver", null)
                .show()
        }

        boton(R.id.btnRetirarme, soyTecnicoAsignado && (d.estado == Estados.ACEPTADA || d.estado == Estados.EN_CAMINO)) {
            Dialogos.pedirMotivo(this, "No podré asistir",
                "La solicitud volverá a estar disponible y el cliente podrá elegir a otro técnico.",
                listOf("Tuve una emergencia", "Se me descompuso el vehículo", "No tengo los materiales", "Me enfermé"),
                "Retirarme") { vm.retirarse(it) }
        }

        // Cada cambio de estado se confirma: no se puede deshacer y le llega un aviso al cliente.
        val siguiente = Estados.siguienteDelTecnico(d.estado)
        boton(R.id.btnAvanzarEstado, soyTecnicoAsignado && siguiente != null) {
            val mensaje = when (siguiente) {
                Estados.EN_CAMINO -> "Se avisará al cliente que vas en camino."
                Estados.EN_PROCESO -> "Se avisará al cliente que comenzaste el trabajo."
                else -> "Se avisará al cliente que el trabajo terminó y podrá calificarte. Ya no podrás cambiar el estado."
            }
            // Para finalizar se necesita al menos una foto del trabajo terminado.
            if (siguiente == Estados.FINALIZADA && d.evidencias.isEmpty()) {
                AlertDialog.Builder(this)
                    .setTitle("Falta la foto del trabajo")
                    .setMessage("Sube al menos una foto del trabajo terminado. Así el cliente tiene prueba y luego podrás finalizar.")
                    .setPositiveButton("Subir foto") { _, _ -> elegirEvidencia() }
                    .setNegativeButton("Volver", null)
                    .show()
                return@boton
            }
            AlertDialog.Builder(this)
                .setTitle("¿Marcar como \"${Estados.texto(siguiente!!)}\"?")
                .setMessage(mensaje)
                .setPositiveButton("Sí, marcar") { _, _ -> vm.avanzarEstado(siguiente) }
                .setNegativeButton("Cancelar", null)
                .show()
        }.text = when (siguiente) {
            Estados.EN_CAMINO -> "Voy en camino"
            Estados.EN_PROCESO -> "Comenzar el trabajo"
            Estados.FINALIZADA -> "Completar servicio"
            else -> ""
        }

        boton(R.id.btnSubirEvidencia, soyTecnicoAsignado && d.puedeSubirEvidencias) {
            elegirEvidencia()
        }
        boton(R.id.btnChat, d.puedeChatear) {
            startActivity(Intent(this, ChatActivity::class.java).putExtra("solicitudId", solicitudId))
        }
        // Calificar aparece cuando el cliente ya respondio "¿El trabajo quedo bien?" (o como atajo si reporto un problema).
        boton(R.id.btnResenar, rol == "Cliente" && d.estado == Estados.FINALIZADA && d.resena == null && d.conformidad != null) {
            startActivity(Intent(this, CalificarActivity::class.java).putExtra("solicitudId", solicitudId))
        }
        val puedeCancelar = rol == "Cliente" && d.estado in setOf(Estados.PENDIENTE, Estados.ACEPTADA, Estados.EN_CAMINO)
        boton(R.id.btnCancelar, puedeCancelar) {
            Dialogos.pedirMotivo(this, "Cancelar solicitud",
                if (d.estado == Estados.EN_CAMINO) "El técnico ya va en camino: le avisaremos con tu motivo." else "Le avisaremos al técnico con tu motivo.",
                listOf("Ya lo resolví", "Encontré otra opción", "Ya no lo necesito", "El técnico no se presentó"),
                "Cancelar solicitud") { vm.cancelar(it) }
        }
        boton(R.id.btnCompartir, true) { compartir(d) }
        boton(R.id.btnComprobante, d.estado == Estados.FINALIZADA) { generarComprobante(d) }
    }

    /** Comparte el servicio por WhatsApp (o cualquier app) para que un familiar sepa quien va a la casa. */
    private fun compartir(d: SolicitudDetalle) {
        val texto = buildString {
            append("Servicio ServiHogar HN #${d.id}\n")
            append("${Ui.nombreCategoria(d.categoria)} · ${Estados.texto(d.estado)}\n")
            d.nombreTecnico?.let { append("Técnico verificado: $it\n") }
            if (d.latitud != null && d.longitud != null) append("Ubicación: https://maps.google.com/?q=${d.latitud},${d.longitud}\n")
        }
        val intent = Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, texto)
        val whatsapp = Intent(intent).setPackage("com.whatsapp")
        try { startActivity(whatsapp) } catch (e: Exception) { startActivity(Intent.createChooser(intent, "Compartir servicio")) }
    }

    private fun generarComprobante(d: SolicitudDetalle) {
        lifecycleScope.launch {
            try {
                val archivo = withContext(Dispatchers.IO) { Comprobante.generar(this@DetalleSolicitudActivity, d) }
                Comprobante.compartir(this@DetalleSolicitudActivity, archivo)
            } catch (e: Exception) {
                Ui.aviso(this@DetalleSolicitudActivity, "No se pudo crear el comprobante")
            }
        }
    }

    // ------------------------------------------------------------------ Oferta (hoja inferior)

    /** Precio y tiempo con selectores; la hoja NO se cierra si falta un dato. */
    private fun mostrarHojaOferta(d: SolicitudDetalle, editar: OfertaDto? = null) {
        val hoja = BottomSheetDialog(this)
        val vista = LayoutInflater.from(this).inflate(R.layout.hoja_oferta, null)
        hoja.setContentView(vista)
        vista.findViewById<TextView>(R.id.tvResumenSolicitud).text = "${Ui.nombreCategoria(d.categoria)} · ${d.descripcion.take(60)}"
        val capaPrecio = vista.findViewById<TextInputLayout>(R.id.capaPrecio)
        val etPrecio = vista.findViewById<TextInputEditText>(R.id.etPrecio)
        val npHoras = vista.findViewById<NumberPicker>(R.id.npHoras).apply { minValue = 0; maxValue = 23; value = 1 }
        val minutos = arrayOf("0", "15", "30", "45")
        val npMinutos = vista.findViewById<NumberPicker>(R.id.npMinutos).apply {
            minValue = 0; maxValue = minutos.size - 1; displayedValues = minutos
        }
        if (editar != null) {
            etPrecio.setText("%.2f".format(java.util.Locale.US, editar.precio))
            val partes = editar.tiempoEstimado.split(":")
            npHoras.value = partes.getOrNull(0)?.toIntOrNull()?.coerceIn(0, 23) ?: 1
            npMinutos.value = minutos.indexOf((partes.getOrNull(1)?.toIntOrNull() ?: 0).toString()).coerceAtLeast(0)
            vista.findViewById<MaterialButton>(R.id.btnEnviarOferta).text = "Guardar cambios"
        }
        vista.findViewById<MaterialButton>(R.id.btnEnviarOferta).setOnClickListener {
            val precio = etPrecio.text.toString().replace(",", ".").toDoubleOrNull()
            val horas = npHoras.value
            val mins = minutos[npMinutos.value].toInt()
            capaPrecio.error = null
            when {
                precio == null || precio <= 0 -> capaPrecio.error = "Escribe un precio mayor a 0"
                precio > 100000 -> capaPrecio.error = "El precio máximo es L 100,000"
                horas == 0 && mins == 0 -> Ui.aviso(this, "Elige un tiempo estimado")
                else -> {
                    if (editar != null) vm.editarOferta(editar.id, precio, Textos.aHhMm(horas, mins))
                    else vm.crearOferta(precio, Textos.aHhMm(horas, mins))
                    hoja.dismiss()
                }
            }
        }
        hoja.show()
    }

    // ------------------------------------------------------------------ Evidencia con notas

    private fun elegirEvidencia() {
        AlertDialog.Builder(this)
            .setTitle("Subir evidencia del trabajo")
            .setItems(arrayOf("Tomar foto", "Elegir de la galería")) { _, i ->
                if (i == 0) {
                    val archivo = File(cacheDir, "evidencia_${System.currentTimeMillis()}.jpg")
                    archivoEvidencia = archivo
                    camaraEvidencia.launch(FileProvider.getUriForFile(this, "$packageName.fileprovider", archivo))
                } else galeriaEvidencia.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly))
            }
            .show()
    }

    /** Prepara la foto y pregunta (opcional) las notas del trabajo antes de subirla. */
    private fun prepararEvidencia(uri: Uri, borrar: File?) {
        lifecycleScope.launch {
            val bytes = withContext(Dispatchers.IO) { Imagenes.prepararJpeg(this@DetalleSolicitudActivity, uri).also { borrar?.delete() } }
                ?: return@launch Ui.aviso(this@DetalleSolicitudActivity, "No se pudo leer esa foto")

            val capa = TextInputLayout(this@DetalleSolicitudActivity, null, com.google.android.material.R.attr.textInputOutlinedStyle).apply {
                hint = "¿Qué hiciste? (opcional)"
                isCounterEnabled = true
                counterMaxLength = 500
            }
            val campo = TextInputEditText(capa.context).apply {
                inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_MULTI_LINE or InputType.TYPE_TEXT_FLAG_CAP_SENTENCES
                filters = arrayOf(InputFilter.LengthFilter(500))
                minLines = 2
                setText(detalle?.notasTecnico.orEmpty())
            }
            capa.addView(campo)
            val contenedor = LinearLayout(this@DetalleSolicitudActivity).apply {
                setPadding(Ui.dp(context, 20f), Ui.dp(context, 4f), Ui.dp(context, 20f), 0)
                addView(capa, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT))
            }
            AlertDialog.Builder(this@DetalleSolicitudActivity)
                .setTitle("Notas del trabajo")
                .setMessage("El cliente verá esta nota junto a la foto.")
                .setView(contenedor)
                .setPositiveButton("Subir evidencia") { _, _ ->
                    vm.subirEvidencias(listOf(Imagenes.parte("fotos", bytes, "evidencia.jpg")), campo.text?.toString()?.trim())
                }
                .setNegativeButton("Cancelar", null)
                .show()
        }
    }
}
