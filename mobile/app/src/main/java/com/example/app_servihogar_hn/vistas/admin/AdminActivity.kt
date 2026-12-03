package com.example.app_servihogar_hn.vistas.admin

import android.content.Intent
import android.os.Bundle
import android.widget.ImageView
import android.widget.TextView
import androidx.appcompat.app.AppCompatActivity
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.Ui

/** Panel del administrador: verificacion de tecnicos, reportes y categorias. */
class AdminActivity : AppCompatActivity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_admin)
        Ui.barra(this, "Panel de administración", "ServiHogar HN")

        opcion(R.id.btnIrTecnicos, R.drawable.ic_escudo, "Verificar técnicos", "Revisa DNI y constancia; aprueba o rechaza",
            AdminTecnicosActivity::class.java)
        opcion(R.id.btnIrDashboard, R.drawable.ic_grafico, "Reportes", "Solicitudes, usuarios, ingresos y calificaciones",
            AdminDashboardActivity::class.java)
        opcion(R.id.btnIrCategorias, R.drawable.ic_categoria, "Categorías de servicio", "Crea, edita precios y activa o desactiva",
            AdminCategoriasActivity::class.java)
    }

    private fun opcion(id: Int, icono: Int, titulo: String, detalle: String, destino: Class<*>) {
        val tarjeta = findViewById<android.view.View>(id)
        tarjeta.findViewById<ImageView>(R.id.ivIcono).setImageResource(icono)
        tarjeta.findViewById<TextView>(R.id.tvTitulo).text = titulo
        tarjeta.findViewById<TextView>(R.id.tvDetalle).text = detalle
        tarjeta.setOnClickListener { startActivity(Intent(this, destino)) }
    }
}
