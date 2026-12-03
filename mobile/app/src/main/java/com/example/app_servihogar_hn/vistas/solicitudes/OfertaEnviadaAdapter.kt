package com.example.app_servihogar_hn.vistas.solicitudes

import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.ImageView
import android.widget.TextView
import androidx.recyclerview.widget.DiffUtil
import androidx.recyclerview.widget.ListAdapter
import androidx.recyclerview.widget.RecyclerView
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.OfertaEnviadaDto
import com.example.app_servihogar_hn.utilidades.DateUtils
import com.example.app_servihogar_hn.utilidades.Textos
import com.example.app_servihogar_hn.vistas.comun.Ui

/** Pestana "Mis ofertas" del tecnico: cada oferta con su resultado (pendiente, aceptada o no seleccionada). */
class OfertaEnviadaAdapter(
    private val onClick: (OfertaEnviadaDto) -> Unit
) : ListAdapter<OfertaEnviadaDto, OfertaEnviadaAdapter.VH>(DIFERENCIA) {

    class VH(view: View) : RecyclerView.ViewHolder(view) {
        val ivCategoria: ImageView = view.findViewById(R.id.ivCategoria)
        val tvCategoria: TextView = view.findViewById(R.id.tvCategoria)
        val tvCliente: TextView = view.findViewById(R.id.tvCliente)
        val tvResultado: TextView = view.findViewById(R.id.tvResultado)
        val tvDescripcion: TextView = view.findViewById(R.id.tvDescripcion)
        val tvPrecio: TextView = view.findViewById(R.id.tvPrecio)
        val tvFecha: TextView = view.findViewById(R.id.tvFecha)
    }

    override fun onCreateViewHolder(parent: ViewGroup, viewType: Int) =
        VH(LayoutInflater.from(parent.context).inflate(R.layout.item_oferta_enviada, parent, false))

    override fun onBindViewHolder(holder: VH, position: Int) {
        val o = getItem(position)
        holder.ivCategoria.setImageResource(Ui.iconoCategoria(o.categoria))
        holder.tvCategoria.text = Ui.nombreCategoria(o.categoria)
        holder.tvCliente.text = "Cliente: ${o.nombreCliente}"
        holder.tvDescripcion.text = o.descripcion
        holder.tvPrecio.text = "L %.2f · %s".format(o.precio, Textos.duracion(o.tiempoEstimado))
        holder.tvFecha.text = DateUtils.formatear(o.fechaCreacion)
        when (o.resultado) {
            "Aceptada" -> Ui.chip(holder.tvResultado, "Aceptada", R.color.exito, R.color.exito_fondo)
            "Pendiente" -> Ui.chip(holder.tvResultado, "Esperando respuesta", R.color.alerta, R.color.alerta_fondo)
            else -> Ui.chip(holder.tvResultado, "No seleccionada", R.color.texto_sec, R.color.superficie_alt)
        }
        holder.itemView.setOnClickListener { onClick(o) }
    }

    companion object {
        private val DIFERENCIA = object : DiffUtil.ItemCallback<OfertaEnviadaDto>() {
            override fun areItemsTheSame(a: OfertaEnviadaDto, b: OfertaEnviadaDto) = a.ofertaId == b.ofertaId
            override fun areContentsTheSame(a: OfertaEnviadaDto, b: OfertaEnviadaDto) = a == b
        }
    }
}
