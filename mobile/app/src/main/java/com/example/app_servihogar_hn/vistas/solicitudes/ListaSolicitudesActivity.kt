package com.example.app_servihogar_hn.vistas.solicitudes

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import android.os.Bundle
import android.view.LayoutInflater
import android.view.View
import android.widget.AdapterView
import android.widget.ArrayAdapter
import android.widget.GridLayout
import android.widget.ImageButton
import android.widget.ImageView
import android.widget.Spinner
import android.widget.TextView
import androidx.activity.OnBackPressedCallback
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.lifecycleScope
import androidx.lifecycle.repeatOnLifecycle
import com.example.app_servihogar_hn.utilidades.EventosApp
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import androidx.swiperefreshlayout.widget.SwipeRefreshLayout
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.CategoriaDto
import com.example.app_servihogar_hn.datos.model.Estados
import com.example.app_servihogar_hn.datos.model.SolicitudListado
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.utilidades.Ubicacion
import com.example.app_servihogar_hn.vistas.admin.AdminActivity
import com.example.app_servihogar_hn.vistas.autenticacion.AuthViewModel
import com.example.app_servihogar_hn.vistas.comun.AvatarView
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.vistas.detalle.DetalleSolicitudActivity
import com.example.app_servihogar_hn.vistas.perfil.PerfilActivity
import com.example.app_servihogar_hn.vistas.tecnico.DocumentosTecnicoActivity
import com.google.android.gms.location.LocationServices
import com.google.android.gms.location.Priority
import com.google.android.material.button.MaterialButtonToggleGroup
import com.google.android.material.card.MaterialCardView
import com.google.android.material.floatingactionbutton.ExtendedFloatingActionButton

/**
 * Pantalla principal (la misma para los tres roles):
 *  - Cliente: categorias para pedir un servicio, y sus solicitudes en "Activas" e "Historial".
 *  - Tecnico: "Mis servicios", "Cercanas" (por GPS y radio) y "Mis ofertas" con su resultado.
 *  - Administrador: todas las solicitudes, con acceso al panel de administracion.
 */
class ListaSolicitudesActivity : AppCompatActivity() {

    private val vm: SolicitudViewModel by viewModels()
    private val authVm: AuthViewModel by viewModels()
    private lateinit var adapter: SolicitudAdapter
    private lateinit var adapterOfertas: OfertaEnviadaAdapter
    private lateinit var recycler: RecyclerView

    private enum class Vista { MIOS, CERCANAS, OFERTAS }
    private var vista = Vista.MIOS
    private var verHistorial = false
    private val radios = listOf(5.0, 10.0, 25.0, 50.0)
    private var radioKm = 10.0
    private var ultimaLista: List<SolicitudListado> = emptyList()

    private val rol get() = TokenManager.rol
    private val esTecnico get() = rol == "Tecnico"
    private val esCliente get() = rol == "Cliente"

    private val permisoUbicacion = registerForActivityResult(ActivityResultContracts.RequestPermission()) { concedido ->
        if (concedido) return@registerForActivityResult buscarCercanas()
        findViewById<MaterialButtonToggleGroup>(R.id.grupoVista).check(R.id.btnVistaMios)
        if (Ubicacion.permisoBloqueado(this, Manifest.permission.ACCESS_FINE_LOCATION)) {
            AlertDialog.Builder(this)
                .setTitle("Ubicación desactivada")
                .setMessage("Para ver solicitudes cercanas, activa el permiso de ubicación en Ajustes → Permisos.")
                .setPositiveButton("Abrir Ajustes") { _, _ -> Ubicacion.abrirAjustesDeLaApp(this) }
                .setNegativeButton("Ahora no", null)
                .show()
        } else {
            Ui.aviso(this, "Se necesita la ubicación para ver solicitudes cercanas")
        }
    }
    private val permisoNotificaciones = registerForActivityResult(ActivityResultContracts.RequestPermission()) { }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_lista_solicitudes)

        onBackPressedDispatcher.addCallback(this, object : OnBackPressedCallback(true) {
            override fun handleOnBackPressed() { moveTaskToBack(true) } // salir sin cerrar sesion
        })

        recycler = findViewById(R.id.recyclerSolicitudes)
        recycler.layoutManager = LinearLayoutManager(this)
        adapter = SolicitudAdapter(onClick = { abrirDetalle(it.id) }, onCancelarAdmin = { confirmarCancelacion(it) })
        adapterOfertas = OfertaEnviadaAdapter { abrirDetalle(it.solicitudId) }
        recycler.adapter = adapter

        configurarEncabezado()
        configurarSegunRol()

        val swipe = findViewById<SwipeRefreshLayout>(R.id.swipe)
        swipe.setColorSchemeColors(Ui.color(this, R.color.marca))
        swipe.setProgressBackgroundColorSchemeColor(Ui.color(this, R.color.superficie))
        swipe.setOnRefreshListener { recargar() }

        vm.lista.observe(this) { lista ->
            ultimaLista = lista
            if (vista != Vista.OFERTAS) mostrarSolicitudes()
        }
        vm.ofertasEnviadas.observe(this) { ofertas ->
            if (vista != Vista.OFERTAS) return@observe
            adapterOfertas.submitList(ofertas)
            mostrarVacio(ofertas.isEmpty(), R.drawable.ic_documento, "Aún no envías ofertas",
                "Revisa la pestaña \"Cercanas\" para encontrar trabajos.")
        }
        vm.categorias.observe(this) { dibujarCategorias(it) }
        vm.cargando.observe(this) { swipe.isRefreshing = it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg, "Reintentar") { recargar() } } }
        authVm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }

        if (esCliente) vm.cargarCategorias()
        pedirPermisoNotificaciones()

        // Recarga automatica en segundo plano (sin indicador): cada 30 s mientras la pantalla se ve
        // y al instante cuando llega una notificacion (nueva oferta, cambio de estado...).
        lifecycleScope.launch {
            repeatOnLifecycle(Lifecycle.State.STARTED) {
                while (true) {
                    delay(30_000)
                    recargar(silencioso = true)
                }
            }
        }
        EventosApp.cambio.observe(this) { recargar(silencioso = true) }
    }

    override fun onResume() {
        super.onResume()
        configurarEncabezado()
        recargar()
        if (esTecnico) authVm.refrescarPerfil { mostrarAvisoVerificacion(); configurarEncabezado() }
    }

    // ------------------------------------------------------------------ Encabezado

    private fun configurarEncabezado() {
        val nombre = TokenManager.nombre ?: "Usuario"
        findViewById<TextView>(R.id.tvSaludo).text = when (rol) {
            "Admin" -> "Administrador"
            "Tecnico" -> if (TokenManager.esTecnicoAprobado()) "Técnico verificado" else "Técnico"
            else -> "Hola,"
        }
        findViewById<TextView>(R.id.tvTitulo).text = nombre.substringBefore(" ")
        val avatar = findViewById<AvatarView>(R.id.avUsuario)
        avatar.mostrar(nombre, TokenManager.avatar, TokenManager.fotoPerfilId, verificado = TokenManager.esTecnicoAprobado())
        val abrirPerfil = View.OnClickListener { startActivity(Intent(this, PerfilActivity::class.java)) }
        avatar.setOnClickListener(abrirPerfil)
        findViewById<ImageButton>(R.id.btnCerrarSesion).setOnClickListener(abrirPerfil)
    }

    private fun configurarSegunRol() {
        findViewById<ImageButton>(R.id.btnAdmin).apply {
            visibility = if (rol == "Admin") View.VISIBLE else View.GONE
            setOnClickListener { startActivity(Intent(this@ListaSolicitudesActivity, AdminActivity::class.java)) }
        }

        findViewById<ExtendedFloatingActionButton>(R.id.btnCrearSolicitud).apply {
            visibility = if (esCliente) View.VISIBLE else View.GONE
            setOnClickListener { startActivity(Intent(this@ListaSolicitudesActivity, CrearSolicitudActivity::class.java)) }
        }
        findViewById<View>(R.id.panelCategorias).visibility = if (esCliente) View.VISIBLE else View.GONE

        findViewById<MaterialButtonToggleGroup>(R.id.grupoFiltro).apply {
            visibility = if (esCliente) View.VISIBLE else View.GONE
            addOnButtonCheckedListener { _, id, marcado ->
                if (!marcado) return@addOnButtonCheckedListener
                verHistorial = id == R.id.btnHistorial
                mostrarSolicitudes()
            }
        }

        if (esTecnico) {
            findViewById<View>(R.id.panelTecnico).visibility = View.VISIBLE
            val grupo = findViewById<MaterialButtonToggleGroup>(R.id.grupoVista)
            grupo.check(R.id.btnVistaMios)
            grupo.addOnButtonCheckedListener { _, id, marcado ->
                if (!marcado) return@addOnButtonCheckedListener
                vista = when (id) {
                    R.id.btnVistaCercanas -> Vista.CERCANAS
                    R.id.btnVistaOfertas -> Vista.OFERTAS
                    else -> Vista.MIOS
                }
                findViewById<View>(R.id.filaRadio).visibility = if (vista == Vista.CERCANAS) View.VISIBLE else View.GONE
                recycler.adapter = if (vista == Vista.OFERTAS) adapterOfertas else adapter
                recargar()
            }

            val spRadio = findViewById<Spinner>(R.id.spRadio)
            spRadio.adapter = ArrayAdapter(this, android.R.layout.simple_spinner_dropdown_item, radios.map { "${it.toInt()} km" })
            spRadio.setSelection(1)
            spRadio.onItemSelectedListener = object : AdapterView.OnItemSelectedListener {
                override fun onItemSelected(p: AdapterView<*>?, v: View?, pos: Int, id: Long) {
                    if (radioKm != radios[pos]) { radioKm = radios[pos]; if (vista == Vista.CERCANAS) recargar() }
                }
                override fun onNothingSelected(p: AdapterView<*>?) = Unit
            }
            mostrarAvisoVerificacion()
        }
    }

    // ------------------------------------------------------------------ Cliente: categorias

    /** Cuadricula de categorias: al tocar una se abre "Solicitar" con esa categoria ya elegida. */
    private fun dibujarCategorias(categorias: List<CategoriaDto>) {
        val grid = findViewById<GridLayout>(R.id.gridCategorias)
        grid.removeAllViews()
        categorias.filter { it.activa }.forEach { c ->
            val tarjeta = LayoutInflater.from(this).inflate(R.layout.item_categoria_inicio, grid, false) as MaterialCardView
            tarjeta.findViewById<ImageView>(R.id.ivIcono).setImageResource(Ui.iconoCategoria(c.nombre))
            tarjeta.findViewById<TextView>(R.id.tvNombre).text = Ui.nombreCategoria(c.nombre)
            tarjeta.findViewById<TextView>(R.id.tvPrecio).text = "L %.0f".format(c.precioBase)
            tarjeta.layoutParams = GridLayout.LayoutParams(
                GridLayout.spec(GridLayout.UNDEFINED, 1f), GridLayout.spec(GridLayout.UNDEFINED, 1f)
            ).apply { width = 0; setMargins(Ui.dp(this@ListaSolicitudesActivity, 4f), Ui.dp(this@ListaSolicitudesActivity, 4f), Ui.dp(this@ListaSolicitudesActivity, 4f), Ui.dp(this@ListaSolicitudesActivity, 4f)) }
            tarjeta.setOnClickListener {
                startActivity(Intent(this, CrearSolicitudActivity::class.java).putExtra(CrearSolicitudActivity.EXTRA_CATEGORIA, c.nombre))
            }
            grid.addView(tarjeta)
        }
    }

    // ------------------------------------------------------------------ Lista

    /**
     * Cliente: primero lo que necesita su atencion.
     *  1. Pendientes CON ofertas (tiene que elegir tecnico)
     *  2. En curso (aceptada, en camino, en proceso)
     *  3. Finalizadas SIN calificar
     *  4. Pendientes sin ofertas (esperando)
     * "Historial" = finalizadas ya calificadas y canceladas. Dentro de cada grupo, la mas reciente primero.
     * Tecnico (Mis servicios): primero los activos y luego los terminados.
     */
    private fun prioridad(s: SolicitudListado): Int = when {
        s.estado == Estados.PENDIENTE && s.cantidadOfertas > 0 -> 0
        s.estado in setOf(Estados.ACEPTADA, Estados.EN_CAMINO, Estados.EN_PROCESO) -> 1
        s.estado == Estados.FINALIZADA && s.resena == null -> 2
        s.estado == Estados.PENDIENTE -> 3
        else -> 4
    }

    private fun enHistorial(s: SolicitudListado) =
        s.estado == Estados.CANCELADA || (s.estado == Estados.FINALIZADA && (s.resena != null || !esCliente))

    private fun mostrarSolicitudes() {
        val porPrioridad = compareBy<SolicitudListado> { prioridad(it) }.thenByDescending { it.fechaCreacion }
        val lista = when {
            esCliente -> ultimaLista.filter { enHistorial(it) == verHistorial }
                .let { if (verHistorial) it.sortedByDescending { s -> s.fechaCreacion } else it.sortedWith(porPrioridad) }
            esTecnico && vista == Vista.MIOS -> ultimaLista.sortedWith(porPrioridad)
            else -> ultimaLista
        }
        adapter.submitList(lista)

        // Aviso "Requieren tu atencion" (solo cliente, pestana Activas)
        val porElegir = ultimaLista.count { esCliente && prioridad(it) == 0 }
        val porCalificar = ultimaLista.count { esCliente && prioridad(it) == 2 }
        findViewById<TextView>(R.id.tvAtencion).apply {
            val partes = listOfNotNull(
                when (porElegir) { 0 -> null; 1 -> "1 solicitud con ofertas por elegir"; else -> "$porElegir solicitudes con ofertas por elegir" },
                when (porCalificar) { 0 -> null; 1 -> "1 servicio por calificar"; else -> "$porCalificar servicios por calificar" }
            )
            visibility = if (esCliente && !verHistorial && partes.isNotEmpty()) View.VISIBLE else View.GONE
            text = "● Requieren tu atención: " + partes.joinToString(" · ")
        }
        when {
            esCliente && verHistorial -> mostrarVacio(lista.isEmpty(), R.drawable.ic_reloj, "Sin historial todavía",
                "Aquí verás tus servicios finalizados o cancelados.")
            esCliente -> mostrarVacio(lista.isEmpty(), R.drawable.ic_herramienta, "No tienes solicitudes activas",
                "Elige un servicio arriba o toca \"Solicitar servicio\".")
            esTecnico && vista == Vista.CERCANAS -> mostrarVacio(lista.isEmpty(), R.drawable.ic_ubicacion,
                "No hay solicitudes cerca", "Prueba con un radio mayor o vuelve más tarde.")
            esTecnico -> mostrarVacio(lista.isEmpty(), R.drawable.ic_herramienta, "Aún no tienes servicios asignados",
                "Cuando un cliente acepte tu oferta, el servicio aparecerá aquí.")
            else -> mostrarVacio(lista.isEmpty(), R.drawable.ic_documento, "No hay solicitudes", "")
        }
    }

    private fun mostrarVacio(vacio: Boolean, icono: Int, titulo: String, texto: String) {
        findViewById<View>(R.id.tvVacio).visibility = if (vacio) View.VISIBLE else View.GONE
        findViewById<ImageView>(R.id.ivVacio).setImageResource(icono)
        findViewById<TextView>(R.id.tvVacioTitulo).text = titulo
        findViewById<TextView>(R.id.tvVacioTexto).text = texto
    }

    private fun mostrarAvisoVerificacion() {
        val aviso = findViewById<TextView>(R.id.tvAvisoVerificacion)
        if (!esTecnico) { aviso.visibility = View.GONE; return }
        val texto = when {
            TokenManager.esTecnicoAprobado() && !TokenManager.disponible ->
                "Estás como \"No disponible\". Actívalo en Mi perfil para recibir trabajos."
            TokenManager.esTecnicoAprobado() -> null
            TokenManager.estadoVerificacion == "Rechazado" ->
                "Tu verificación fue rechazada: ${TokenManager.motivoRechazo}. Toca aquí para subir tus documentos de nuevo."
            TokenManager.documentosCompletos -> "Tus documentos están en revisión. Aún no puedes enviar ofertas."
            else -> "Sube tu DNI y tu constancia de oficio para poder ofertar. Toca aquí."
        }
        aviso.visibility = if (texto == null) View.GONE else View.VISIBLE
        aviso.text = texto
        aviso.setOnClickListener {
            val destino = if (TokenManager.esTecnicoAprobado()) PerfilActivity::class.java else DocumentosTecnicoActivity::class.java
            startActivity(Intent(this, destino))
        }
    }

    private fun recargar(silencioso: Boolean = false) {
        when {
            esTecnico && vista == Vista.CERCANAS -> if (!silencioso) buscarCercanas() // usa el GPS: solo cuando la persona lo pide
            esTecnico && vista == Vista.OFERTAS -> vm.cargarOfertasEnviadas(silencioso)
            else -> vm.cargarLista(silencioso)
        }
    }

    /** Usa el GPS del telefono para pedir a la API las solicitudes pendientes cercanas. */
    private fun buscarCercanas() {
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.ACCESS_FINE_LOCATION) != PackageManager.PERMISSION_GRANTED) {
            permisoUbicacion.launch(Manifest.permission.ACCESS_FINE_LOCATION)
            return
        }
        LocationServices.getFusedLocationProviderClient(this)
            .getCurrentLocation(Priority.PRIORITY_BALANCED_POWER_ACCURACY, null)
            .addOnSuccessListener { ubicacion ->
                if (ubicacion != null) vm.cargarCercanas(ubicacion.latitude, ubicacion.longitude, radioKm)
                else Ui.aviso(this, "No se pudo obtener tu ubicación. Activa el GPS.", "Reintentar") { buscarCercanas() }
            }
    }

    private fun abrirDetalle(solicitudId: Int) {
        startActivity(Intent(this, DetalleSolicitudActivity::class.java).putExtra("solicitudId", solicitudId))
    }

    private fun confirmarCancelacion(solicitud: SolicitudListado) {
        com.example.app_servihogar_hn.vistas.comun.Dialogos.pedirMotivo(this, "Cancelar solicitud #${solicitud.id}",
            "Se avisará al cliente y al técnico con este motivo.",
            listOf("Reporte de mal uso", "Solicitud duplicada", "Pedido del cliente", "Datos falsos o incompletos"),
            "Cancelar solicitud") { vm.cancelar(solicitud.id, it) }
    }

    private fun pedirPermisoNotificaciones() {
        if (Build.VERSION.SDK_INT >= 33 &&
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) {
            permisoNotificaciones.launch(Manifest.permission.POST_NOTIFICATIONS)
        }
    }
}
