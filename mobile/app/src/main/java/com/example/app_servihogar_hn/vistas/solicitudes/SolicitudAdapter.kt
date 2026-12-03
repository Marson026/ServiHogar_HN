package com.example.app_servihogar_hn.vistas.solicitudes

import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.ImageView
import android.widget.TextView
import androidx.recyclerview.widget.DiffUtil
import androidx.recyclerview.widget.ListAdapter
import androidx.recyclerview.widget.RecyclerView
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.Estados
import com.example.app_servihogar_hn.datos.model.SolicitudListado
import com.example.app_servihogar_hn.utilidades.DateUtils
import com.example.app_servihogar_hn.utilidades.TokenManager
import com.example.app_servihogar_hn.vistas.comun.AvatarView
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.google.android.material.progressindicator.LinearProgressIndicator

/**
 * Lista de solicitudes con ListAdapter + DiffUtil: al recargar solo se redibujan
 * las tarjetas que cambiaron (antes se redibujaba toda la lista).
 */
class SolicitudAdapter(
    private val onClick: (SolicitudListado) -> Unit,
    private val onCancelarAdmin: (SolicitudListado) -> Unit
) : ListAdapter<SolicitudListado, SolicitudAdapter.VH>(DIFERENCIA) {

    /** Compatibilidad con el codigo anterior. */
    fun actualizar(nuevos: List<SolicitudListado>) = submitList(nuevos)

    class VH(view: View) : RecyclerView.ViewHolder(view) {
        val ivCategoria: ImageView = view.findViewById(R.id.ivCategoria)
        val tvCategoria: TextView = view.findViewById(R.id.tvCategoria)
        val tvFecha: TextView = view.findViewById(R.id.tvFecha)
        val tvDescripcion: TextView = view.findViewById(R.id.tvDescripcion)
        val tvEstado: TextView = view.findViewById(R.id.tvEstado)
        val progreso: LinearProgressIndicator = view.findViewById(R.id.progreso)
        val avPersona: AvatarView = view.findViewById(R.id.avPersona)
        val tvPersona: TextView = view.findViewById(R.id.tvCliente)
        val tvExtra: TextView = view.findViewById(R.id.tvExtra)
        val tvResena: TextView = view.findViewById(R.id.tvResenaLista)
        val btnCancelarAdmin: Button = view.findViewById(R.id.btnCancelarSolicitudAdmin)
    }

    override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): VH =
        VH(LayoutInflater.from(parent.context).inflate(R.layout.item_solicitud, parent, false))

    override fun onBindViewHolder(holder: VH, position: Int) {
        val item = getItem(position)
        val rol = TokenManager.rol

        holder.ivCategoria.setImageResource(Ui.iconoCategoria(item.categoria))
        holder.tvCategoria.text = Ui.nombreCategoria(item.categoria)
        holder.tvFecha.text = DateUtils.formatear(item.fechaCreacion)
        holder.tvDescripcion.text = item.descripcion
        Ui.chipEstado(holder.tvEstado, item.estado)

        // Barra de avance para servicios en curso.
        val avance = when (item.estado) {
            Estados.ACEPTADA -> 25; Estados.EN_CAMINO -> 50; Estados.EN_PROCESO -> 75; else -> null
        }
        holder.progreso.visibility = if (avance != null) View.VISIBLE else View.GONE
        if (avance != null) holder.progreso.setProgressCompat(avance, false)

        // Quien aparece abajo: el tecnico para el cliente; el cliente para el tecnico y el admin.
        val (nombre, avatar, foto) = if (rol == "Cliente")
            Triple(item.nombreTecnico, item.avatarTecnico, item.fotoTecnicoId)
        else Triple(item.nombreCliente, item.avatarCliente, item.fotoClienteId)

        if (nombre != null) {
            holder.avPersona.visibility = View.VISIBLE
            holder.avPersona.mostrar(nombre, avatar, foto, verificado = rol == "Cliente")
            holder.tvPersona.text = if (rol == "Cliente") "Técnico: $nombre" else "Cliente: $nombre"
        } else {
            holder.avPersona.visibility = View.GONE
            holder.tvPersona.text = "Esperando ofertas de técnicos"
        }

        holder.tvExtra.text = when {
            item.distanciaKm != null -> "a ${"%.1f".format(item.distanciaKm)} km" + when {
                item.yaOferte -> " · ya ofertaste"
                item.cantidadOfertas == 0 -> " · sé el primero en ofertar"
                item.cantidadOfertas == 1 -> " · 1 oferta"
                else -> " · ${item.cantidadOfertas} ofertas"
            }
            item.estado == Estados.PENDIENTE -> when (item.cantidadOfertas) {
                0 -> ""; 1 -> "1 oferta"; else -> "${item.cantidadOfertas} ofertas"
            }
            rol == "Cliente" && item.estado == Estados.FINALIZADA && item.resena == null -> "Califica ★"
            else -> ""
        }

        // Lo que requiere accion del cliente se resalta: ofertas por elegir o servicio por calificar.
        val requiereAccion = rol == "Cliente" &&
            ((item.estado == Estados.PENDIENTE && item.cantidadOfertas > 0) || (item.estado == Estados.FINALIZADA && item.resena == null))
        val tarjeta = holder.itemView as com.google.android.material.card.MaterialCardView
        tarjeta.strokeColor = Ui.color(tarjeta.context, if (requiereAccion) R.color.accion else R.color.borde)
        tarjeta.strokeWidth = Ui.dp(tarjeta.context, if (requiereAccion) 2f else 1f)
        holder.tvExtra.setTextColor(Ui.color(tarjeta.context, if (requiereAccion) R.color.accion else R.color.marca))
        if (rol == "Cliente" && item.estado == Estados.PENDIENTE && item.cantidadOfertas > 0) {
            Ui.chip(holder.tvEstado, if (item.cantidadOfertas == 1) "1 oferta · Elegir" else "${item.cantidadOfertas} ofertas · Elegir",
                R.color.sobre_accion, R.color.accion)
            holder.tvExtra.text = ""
        }

        if (item.vencida) {
            Ui.chip(holder.tvEstado, if (rol == "Cliente") "Vencida · Republicar" else "Vencida", R.color.alerta, R.color.alerta_fondo)
            holder.tvPersona.text = "Pasaron 7 días sin elegir técnico"
        }
        if (item.conformidad == "Problema") Ui.chip(holder.tvEstado, "Problema reportado", R.color.error, R.color.error_fondo)

        holder.tvResena.visibility = if (item.resena != null) View.VISIBLE else View.GONE
        item.resena?.let { holder.tvResena.text = "★".repeat(it.calificacion) + "  " + it.comentario }

        val puedeCancelar = rol == "Admin" && item.estado != Estados.FINALIZADA && item.estado != Estados.CANCELADA
        holder.btnCancelarAdmin.visibility = if (puedeCancelar) View.VISIBLE else View.GONE
        holder.btnCancelarAdmin.setOnClickListener { onCancelarAdmin(item) }

        holder.itemView.setOnClickListener { onClick(item) }
    }

    companion object {
        private val DIFERENCIA = object : DiffUtil.ItemCallback<SolicitudListado>() {
            override fun areItemsTheSame(a: SolicitudListado, b: SolicitudListado) = a.id == b.id
            override fun areContentsTheSame(a: SolicitudListado, b: SolicitudListado) = a == b
        }
    }
}
