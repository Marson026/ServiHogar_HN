package com.example.app_servihogar_hn.vistas.admin

import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.TextView
import androidx.recyclerview.widget.RecyclerView
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.CategoriaDto

class CategoriaAdminAdapter(
    private val onEditar: (CategoriaDto) -> Unit,
    private val onCambiarEstado: (CategoriaDto) -> Unit
) : RecyclerView.Adapter<CategoriaAdminAdapter.VH>() {

    private var items: List<CategoriaDto> = emptyList()

    fun actualizar(nuevos: List<CategoriaDto>) {
        items = nuevos
        notifyDataSetChanged()
    }

    class VH(view: View) : RecyclerView.ViewHolder(view) {
        val ivIcono: android.widget.ImageView = view.findViewById(R.id.ivIcono)
        val tvNombre: TextView = view.findViewById(R.id.tvNombreCategoria)
        val tvPrecio: TextView = view.findViewById(R.id.tvPrecioCategoria)
        val btnEditar: View = view.findViewById(R.id.btnEditarCategoria)
        val swActiva: com.google.android.material.materialswitch.MaterialSwitch = view.findViewById(R.id.btnEstadoCategoria)
    }

    override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): VH =
        VH(LayoutInflater.from(parent.context).inflate(R.layout.item_categoria_admin, parent, false))

    override fun onBindViewHolder(holder: VH, position: Int) {
        val item = items[position]
        holder.ivIcono.setImageResource(com.example.app_servihogar_hn.vistas.comun.Ui.iconoCategoria(item.nombre))
        holder.tvNombre.text = com.example.app_servihogar_hn.vistas.comun.Ui.nombreCategoria(item.nombre)
        holder.itemView.alpha = if (item.activa) 1f else 0.55f
        holder.tvPrecio.text = "Visita L %.2f".format(item.precioBase) + if (item.activa) "" else " · inactiva"
        holder.swActiva.setOnCheckedChangeListener(null)
        holder.swActiva.isChecked = item.activa
        holder.swActiva.setOnCheckedChangeListener { boton, _ ->
            boton.isChecked = item.activa // el cambio real lo confirma la pantalla y luego se recarga la lista
            onCambiarEstado(item)
        }
        holder.btnEditar.setOnClickListener { onEditar(item) }
    }

    override fun getItemCount(): Int = items.size
}
