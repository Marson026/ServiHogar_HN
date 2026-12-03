package com.example.app_servihogar_hn.vistas.solicitudes

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.BitmapFactory
import android.net.Uri
import android.os.Bundle
import android.speech.RecognizerIntent
import android.view.Gravity
import android.view.View
import android.widget.AdapterView
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.Spinner
import android.widget.TextView
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat
import androidx.core.content.FileProvider
import androidx.lifecycle.lifecycleScope
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.datos.model.CategoriaDto
import com.example.app_servihogar_hn.utilidades.Imagenes
import com.example.app_servihogar_hn.utilidades.Ubicacion
import com.google.android.gms.location.LocationServices
import com.google.android.gms.location.Priority
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.File
import java.util.Locale

/**
 * Solicitar servicio: categoria, descripcion, hasta 5 fotos (camara o galeria) y ubicacion GPS.
 * Las fotos se envian como multipart/form-data.
 *
 * El borrador (fotos, ubicacion, categoria) vive en SolicitudViewModel con SavedStateHandle,
 * asi no se pierde al girar el telefono ni al volver de la camara.
 */
class CrearSolicitudActivity : AppCompatActivity() {

    companion object {
        /** Categoria elegida desde la cuadricula del inicio. */
        const val EXTRA_CATEGORIA = "categoria"
    }

    private val vm: SolicitudViewModel by viewModels()
    private var categorias: List<CategoriaDto> = emptyList()

    private val permisoCamara = registerForActivityResult(ActivityResultContracts.RequestPermission()) { concedido ->
        if (concedido) abrirCamara()
        else avisarPermisoNegado(Manifest.permission.CAMERA, "Sin permiso de cámara no se pueden tomar fotos.")
    }

    private val permisoUbicacion = registerForActivityResult(ActivityResultContracts.RequestPermission()) { concedido ->
        if (concedido) obtenerUbicacion()
        else {
            mostrarUbicacion("Sin permiso de ubicación. Toca \"Actualizar\" para darlo.")
            avisarPermisoNegado(Manifest.permission.ACCESS_FINE_LOCATION,
                "Sin la ubicación, los técnicos cercanos no verán tu solicitud.")
        }
    }

    private val camara = registerForActivityResult(ActivityResultContracts.TakePicture()) { ok ->
        val ruta = vm.fotoPendiente
        vm.fotoPendiente = null
        if (ok && ruta != null) prepararYAgregar(Uri.fromFile(File(ruta)), borrarOriginal = File(ruta))
    }

    private val galeria = registerForActivityResult(
        ActivityResultContracts.PickMultipleVisualMedia(SolicitudViewModel.MAX_FOTOS)
    ) { uris ->
        val libres = SolicitudViewModel.MAX_FOTOS - vm.fotos.value.orEmpty().size
        if (uris.size > libres) Ui.aviso(this, "Solo se agregaron $libres foto(s): el máximo es 5.")
        uris.take(libres).forEach { prepararYAgregar(it) }
    }

    private val dictado = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { r ->
        if (r.resultCode == Activity.RESULT_OK) {
            r.data?.getStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS)?.firstOrNull()?.let {
                findViewById<EditText>(R.id.etDescripcion).append("$it ")
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_crear_solicitud)
        com.example.app_servihogar_hn.vistas.comun.Ui.barra(this, "Solicitar servicio", "Técnicos verificados cerca de ti")

        val spCategoria = findViewById<Spinner>(R.id.spCategoria)
        val etDescripcion = findViewById<EditText>(R.id.etDescripcion)
        val btnGuardar = findViewById<Button>(R.id.btnGuardarSolicitud)

        findViewById<Button>(R.id.btnTomarFoto).setOnClickListener {
            if (!hayEspacioParaFotos()) return@setOnClickListener
            if (ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) abrirCamara()
            else permisoCamara.launch(Manifest.permission.CAMERA)
        }

        findViewById<Button>(R.id.btnGaleria).setOnClickListener {
            if (!hayEspacioParaFotos()) return@setOnClickListener
            galeria.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly))
        }

        findViewById<Button>(R.id.btnDictar).setOnClickListener {
            val intent = Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                .putExtra(RecognizerIntent.EXTRA_LANGUAGE, Locale.getDefault())
            try { dictado.launch(intent) } catch (e: Exception) { Ui.aviso(this, "El dictado no está disponible en este teléfono") }
        }

        findViewById<Button>(R.id.btnActualizarUbicacion).setOnClickListener { pedirUbicacion() }
        findViewById<Button>(R.id.btnVerMapaNueva).setOnClickListener {
            val lat = vm.latitud; val lng = vm.longitud
            if (lat != null && lng != null) Ubicacion.abrirMapa(this, lat, lng)
        }

        spCategoria.onItemSelectedListener = object : AdapterView.OnItemSelectedListener {
            override fun onItemSelected(p: AdapterView<*>?, v: View?, pos: Int, id: Long) {
                categorias.getOrNull(pos)?.let {
                    vm.categoriaElegida = it.nombre
                    findViewById<TextView>(R.id.tvPrecioVisita).text = "Visita de diagnóstico: L ${"%.2f".format(it.precioBase)}"
                }
            }
            override fun onNothingSelected(p: AdapterView<*>?) = Unit
        }

        btnGuardar.setOnClickListener {
            val categoria = categorias.getOrNull(spCategoria.selectedItemPosition)?.nombre
                ?: return@setOnClickListener Ui.aviso(this, "No se pudieron cargar las categorías. Revisa tu internet.")
            if (vm.latitud == null) {
                AlertDialog.Builder(this)
                    .setTitle("Falta la ubicación")
                    .setMessage("Sin ubicación, los técnicos cercanos no verán tu solicitud. ¿Enviarla de todos modos?")
                    .setPositiveButton("Enviar igual") { _, _ -> enviar(categoria, etDescripcion.text.toString()) }
                    .setNegativeButton("Obtener ubicación") { _, _ -> pedirUbicacion() }
                    .show()
            } else enviar(categoria, etDescripcion.text.toString())
        }

        vm.categorias.observe(this) { lista ->
            categorias = lista
            spCategoria.adapter = ArrayAdapter(this, android.R.layout.simple_spinner_dropdown_item, lista.map { it.nombre })
            // Al girar el telefono se conserva la categoria que ya habia elegido.
            val indice = lista.indexOfFirst { it.nombre == vm.categoriaElegida }
            if (indice >= 0) spCategoria.setSelection(indice)
        }
        vm.fotos.observe(this) { dibujarFotos(it) }
        vm.cargando.observe(this) { btnGuardar.isEnabled = !it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        vm.creada.observe(this) { if (it.consumir() != null) finish() }

        if (vm.categoriaElegida == null) vm.categoriaElegida = intent.getStringExtra(EXTRA_CATEGORIA)
        vm.cargarCategorias()

        // Si ya habia ubicacion (por ejemplo, despues de girar el telefono) no se vuelve a pedir.
        val texto = vm.textoUbicacion
        if (vm.latitud != null && texto != null) mostrarUbicacion(texto, conMapa = true) else pedirUbicacion()
    }

    private fun enviar(categoria: String, descripcion: String) {
        val partes = vm.fotos.value.orEmpty().mapIndexedNotNull { i, ruta ->
            File(ruta).takeIf { it.exists() }?.readBytes()?.let { Imagenes.parte("fotos", it, "foto${i + 1}.jpg") }
        }
        vm.crearSolicitud(categoria, descripcion, partes, vm.latitud, vm.longitud)
    }

    private fun hayEspacioParaFotos(): Boolean {
        if (vm.fotos.value.orEmpty().size < SolicitudViewModel.MAX_FOTOS) return true
        Ui.aviso(this, "Ya tienes 5 fotos, el máximo. Quita una para agregar otra.")
        return false
    }

    // ---------------- Ubicacion ----------------

    private fun pedirUbicacion() {
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED) obtenerUbicacion()
        else permisoUbicacion.launch(Manifest.permission.ACCESS_FINE_LOCATION)
    }

    private fun obtenerUbicacion() {
        mostrarUbicacion("Obteniendo tu ubicación...")
        try {
            LocationServices.getFusedLocationProviderClient(this)
                .getCurrentLocation(Priority.PRIORITY_HIGH_ACCURACY, null)
                .addOnSuccessListener { ubicacion ->
                    if (ubicacion == null) {
                        mostrarUbicacion("No se pudo obtener la ubicación. Activa el GPS y toca \"Actualizar\".")
                        return@addOnSuccessListener
                    }
                    vm.latitud = ubicacion.latitude
                    vm.longitud = ubicacion.longitude
                    lifecycleScope.launch {
                        // Se muestra una direccion entendible; si no hay, al menos que se obtuvo.
                        val direccion = Ubicacion.direccion(this@CrearSolicitudActivity, ubicacion.latitude, ubicacion.longitude)
                        val texto = "📍 " + (direccion ?: "Ubicación obtenida (precisión ${ubicacion.accuracy.toInt()} m)")
                        vm.textoUbicacion = texto
                        mostrarUbicacion(texto, conMapa = true)
                    }
                }
        } catch (e: SecurityException) {
            mostrarUbicacion("Sin permiso de ubicación.")
        }
    }

    private fun mostrarUbicacion(texto: String, conMapa: Boolean = false) {
        findViewById<TextView>(R.id.tvUbicacion).text = texto
        findViewById<Button>(R.id.btnVerMapaNueva).visibility = if (conMapa) View.VISIBLE else View.GONE
    }

    /** Si el permiso quedo bloqueado ("No volver a preguntar"), se ofrece abrir los Ajustes. */
    private fun avisarPermisoNegado(permiso: String, motivo: String) {
        if (Ubicacion.permisoBloqueado(this, permiso)) {
            AlertDialog.Builder(this)
                .setTitle("Permiso desactivado")
                .setMessage("$motivo\n\nPuedes activarlo en Ajustes → Permisos.")
                .setPositiveButton("Abrir Ajustes") { _, _ -> Ubicacion.abrirAjustesDeLaApp(this) }
                .setNegativeButton("Ahora no", null)
                .show()
        } else {
            Ui.aviso(this, motivo)
        }
    }

    // ---------------- Fotos ----------------

    private fun abrirCamara() {
        val archivo = File(cacheDir, "camara_${System.currentTimeMillis()}.jpg")
        vm.fotoPendiente = archivo.absolutePath
        camara.launch(FileProvider.getUriForFile(this, "$packageName.fileprovider", archivo))
    }

    /** Reduce y comprime la foto en segundo plano y la guarda en la cache de la app. */
    private fun prepararYAgregar(uri: Uri, borrarOriginal: File? = null) {
        lifecycleScope.launch {
            val ruta = withContext(Dispatchers.IO) {
                val bytes = Imagenes.prepararJpeg(this@CrearSolicitudActivity, uri) ?: return@withContext null
                val destino = File(cacheDir, "solicitud_${System.nanoTime()}.jpg")
                destino.writeBytes(bytes)
                borrarOriginal?.delete()
                destino.absolutePath
            }
            if (ruta != null) vm.agregarFoto(ruta)
            else Ui.aviso(this@CrearSolicitudActivity, "No se pudo leer esa foto")
        }
    }

    /** Miniaturas: tocar la foto la muestra en grande; la ✕ la quita despues de confirmar. */
    private fun dibujarFotos(rutas: List<String>) {
        val contenedor = findViewById<LinearLayout>(R.id.contenedorFotos)
        contenedor.removeAllViews()
        val densidad = resources.displayMetrics.density
        val lado = (96 * densidad).toInt()
        rutas.forEachIndexed { i, ruta ->
            val bitmap = BitmapFactory.decodeFile(ruta) ?: return@forEachIndexed
            val marco = FrameLayout(this).apply {
                layoutParams = LinearLayout.LayoutParams(lado, lado).apply { marginEnd = (8 * densidad).toInt() }
            }
            marco.addView(ImageView(this).apply {
                layoutParams = FrameLayout.LayoutParams(lado, lado)
                scaleType = ImageView.ScaleType.CENTER_CROP
                setImageBitmap(bitmap)
                contentDescription = "Foto ${i + 1}. Toca para verla en grande"
                setOnClickListener { verEnGrande(ruta) }
            })
            marco.addView(TextView(this).apply {
                text = "✕"
                textSize = 16f
                setTextColor(ContextCompat.getColor(this@CrearSolicitudActivity, R.color.blanco))
                setBackgroundColor(0x99000000.toInt())
                gravity = Gravity.CENTER
                val boton = (32 * densidad).toInt()
                layoutParams = FrameLayout.LayoutParams(boton, boton, Gravity.TOP or Gravity.END)
                contentDescription = "Quitar foto ${i + 1}"
                setOnClickListener {
                    AlertDialog.Builder(this@CrearSolicitudActivity)
                        .setMessage("¿Quitar esta foto?")
                        .setPositiveButton("Quitar") { _, _ -> vm.quitarFoto(ruta) }
                        .setNegativeButton("Cancelar", null)
                        .show()
                }
            })
            contenedor.addView(marco)
        }
        findViewById<TextView>(R.id.tvTituloFotos).text = "3 · Fotos del problema (${rutas.size}/${SolicitudViewModel.MAX_FOTOS})"
    }

    private fun verEnGrande(ruta: String) {
        val imagen = ImageView(this).apply {
            adjustViewBounds = true
            setImageBitmap(BitmapFactory.decodeFile(ruta))
        }
        AlertDialog.Builder(this).setView(imagen).setPositiveButton("Cerrar", null).show()
    }
}
