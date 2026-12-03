package com.example.app_servihogar_hn.vistas.admin

import android.graphics.Color
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.TextView
import androidx.recyclerview.widget.RecyclerView
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.AvatarView
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.datos.model.TecnicoAdminDto

class TecnicoAdminAdapter(
    private val onAprobar: (TecnicoAdminDto) -> Unit,
    private val onRechazar: (TecnicoAdminDto) -> Unit,
    private val onVerDocumento: (archivoId: Int) -> Unit
) : RecyclerView.Adapter<TecnicoAdminAdapter.VH>() {

    private var items: List<TecnicoAdminDto> = emptyList()

    fun actualizar(nuevos: List<TecnicoAdminDto>) {
        items = nuevos
        notifyDataSetChanged()
    }

    class VH(view: View) : RecyclerView.ViewHolder(view) {
        val tvNombre: TextView = view.findViewById(R.id.tvNombreTecnico)
        val tvCorreo: TextView = view.findViewById(R.id.tvCorreoTecnico)
        val tvEstado: TextView = view.findViewById(R.id.tvEstadoTecnico)
        val btnDni: Button = view.findViewById(R.id.btnVerDni)
        val btnConstancia: Button = view.findViewById(R.id.btnVerConstancia)
        val btnAprobar: Button = view.findViewById(R.id.btnAprobarTecnico)
        val btnRechazar: Button = view.findViewById(R.id.btnRechazarTecnico)
    }

    override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): VH =
        VH(LayoutInflater.from(parent.context).inflate(R.layout.item_tecnico_admin, parent, false))

    override fun onBindViewHolder(holder: VH, position: Int) {
        val t = items[position]
        val v = holder.itemView
        v.findViewById<AvatarView>(R.id.avTecnico).mostrar(t.nombre, null, null, verificado = t.estadoVerificacion == "Aprobado")
        holder.tvNombre.text = t.nombre
        holder.tvCorreo.text = t.correo + (t.calificacionPromedio?.let { "  ·  ★ %.1f (%d)".format(it, t.totalResenas) } ?: "")
        when (t.estadoVerificacion) {
            "Aprobado" -> Ui.chip(holder.tvEstado, "Aprobado", R.color.exito, R.color.exito_fondo)
            "Rechazado" -> Ui.chip(holder.tvEstado, "Rechazado", R.color.error, R.color.error_fondo)
            else -> Ui.chip(holder.tvEstado, "Pendiente", R.color.alerta, R.color.alerta_fondo)
        }
        v.findViewById<TextView>(R.id.tvMotivo).apply {
            text = t.motivoRechazo?.let { "Motivo: $it" }
            visibility = if (t.motivoRechazo.isNullOrBlank()) View.GONE else View.VISIBLE
        }

        val tieneDocumentos = t.documentoDniId != null && t.constanciaOficioId != null
        holder.btnDni.isEnabled = t.documentoDniId != null
        holder.btnConstancia.isEnabled = t.constanciaOficioId != null
        holder.btnDni.text = if (t.documentoDniId != null) "Ver DNI" else "Sin DNI"
        holder.btnConstancia.text = if (t.constanciaOficioId != null) "Constancia" else "Sin constancia"
        holder.btnDni.setOnClickListener { t.documentoDniId?.let(onVerDocumento) }
        holder.btnConstancia.setOnClickListener { t.constanciaOficioId?.let(onVerDocumento) }

        // No se puede aprobar sin documentos (la API tambien lo impide con 409).
        holder.btnAprobar.isEnabled = tieneDocumentos && t.estadoVerificacion != "Aprobado"
        holder.btnRechazar.isEnabled = t.estadoVerificacion != "Rechazado"
        holder.btnAprobar.setOnClickListener { onAprobar(t) }
        holder.btnRechazar.setOnClickListener { onRechazar(t) }
    }

    override fun getItemCount(): Int = items.size
}
