package com.example.app_servihogar_hn.vistas.perfil

import android.os.Bundle
import android.view.LayoutInflater
import android.view.View
import android.widget.LinearLayout
import android.widget.TextView
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.swiperefreshlayout.widget.SwipeRefreshLayout
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.PerfilTecnicoDto
import com.example.app_servihogar_hn.utilidades.DateUtils
import com.example.app_servihogar_hn.vistas.comun.AvatarView
import com.example.app_servihogar_hn.vistas.comun.Ui

/**
 * Perfil publico del tecnico (lo abre el cliente desde una oferta):
 * foto, oficios, "sobre mi", calificacion, trabajos terminados y resenas. Sin correo ni telefono.
 */
class PerfilTecnicoActivity : AppCompatActivity() {

    companion object { const val EXTRA_ID = "tecnicoId" }

    private val vm: PerfilViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_perfil_tecnico)
        Ui.barra(this, "Perfil del técnico")

        val id = intent.getIntExtra(EXTRA_ID, 0)
        val swipe = findViewById<SwipeRefreshLayout>(R.id.swipe)
        swipe.setOnRefreshListener { vm.cargarPerfilTecnico(id) }
        swipe.setColorSchemeColors(Ui.color(this, R.color.marca))

        vm.perfilTecnico.observe(this) { mostrar(it) }
        vm.cargando.observe(this) { swipe.isRefreshing = it }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg, "Reintentar") { vm.cargarPerfilTecnico(id) } } }
        vm.cargarPerfilTecnico(id)
    }

    private fun mostrar(p: PerfilTecnicoDto) {
        findViewById<AvatarView>(R.id.avTecnico).mostrar(p.nombre, p.avatar, p.fotoPerfilId, verificado = p.verificado)
        findViewById<TextView>(R.id.tvNombre).text = p.nombre
        val tvVerificado = findViewById<TextView>(R.id.tvVerificado)
        if (p.verificado) Ui.chip(tvVerificado, "✓ DNI y oficio verificados", R.color.exito, R.color.exito_fondo)
        else Ui.chip(tvVerificado, "Verificación pendiente", R.color.alerta, R.color.alerta_fondo)
        findViewById<TextView>(R.id.tvEspecialidad).apply {
            text = p.especialidad ?: ""
            visibility = if (p.especialidad.isNullOrBlank()) View.GONE else View.VISIBLE
        }
        findViewById<TextView>(R.id.tvSobreMi).apply {
            text = p.sobreMi?.let { "“$it”" } ?: ""
            visibility = if (p.sobreMi.isNullOrBlank()) View.GONE else View.VISIBLE
        }

        metrica(R.id.metricaCalificacion, p.calificacion?.let { "★ %.1f".format(it) } ?: "—",
            if (p.totalResenas == 1) "1 reseña" else "${p.totalResenas} reseñas")
        metrica(R.id.metricaTrabajos, p.trabajosFinalizados.toString(), "Trabajos")
        metrica(R.id.metricaDesde, p.miembroDesde?.let { DateUtils.formatear(it).substringBefore(" ").takeLast(4) } ?: "—", "Miembro desde")

        val lista = findViewById<LinearLayout>(R.id.listaResenas)
        lista.removeAllViews()
        findViewById<View>(R.id.tvSinResenas).visibility = if (p.resenas.isEmpty()) View.VISIBLE else View.GONE
        p.resenas.forEach { r ->
            val v = LayoutInflater.from(this).inflate(R.layout.item_resena, lista, false)
            v.findViewById<AvatarView>(R.id.avCliente).mostrar(r.nombreCliente, null, null)
            v.findViewById<TextView>(R.id.tvCliente).text = r.nombreCliente
            v.findViewById<TextView>(R.id.tvFecha).text = DateUtils.formatear(r.fecha).substringBefore(" ")
            v.findViewById<TextView>(R.id.tvEstrellas).text = "★".repeat(r.calificacion) + "☆".repeat(5 - r.calificacion)
            v.findViewById<TextView>(R.id.tvComentario).apply {
                text = r.comentario
                visibility = if (r.comentario.isBlank()) View.GONE else View.VISIBLE
            }
            lista.addView(v)
        }
    }

    private fun metrica(id: Int, valor: String, etiqueta: String) {
        val v = findViewById<View>(id)
        v.findViewById<TextView>(R.id.tvValor).text = valor
        v.findViewById<TextView>(R.id.tvEtiqueta).text = etiqueta
    }
}
