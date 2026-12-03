package com.example.app_servihogar_hn.vistas.admin

import androidx.appcompat.app.AlertDialog
import android.content.Intent
import android.os.Bundle
import android.widget.EditText
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.datos.model.TecnicoAdminDto
import com.example.app_servihogar_hn.vistas.detalle.FullScreenImageActivity

/** Verificacion de tecnicos: el admin ve DNI y constancia y aprueba o rechaza (con motivo). */
class AdminTecnicosActivity : AppCompatActivity() {

    private val vm: AdminViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_admin_tecnicos)
        Ui.barra(this, "Verificar técnicos", "Primero los pendientes")

        val adapter = TecnicoAdminAdapter(
            onAprobar = { t ->
                AlertDialog.Builder(this)
                    .setTitle("Aprobar a ${t.nombre}")
                    .setMessage("Podrá enviar ofertas a los clientes. Se le enviará un aviso.")
                    .setPositiveButton("Aprobar") { _, _ -> vm.aprobar(t) }
                    .setNegativeButton("Cancelar", null)
                    .show()
            },
            onRechazar = { pedirMotivo(it) },
            onVerDocumento = { id ->
                startActivity(Intent(this, FullScreenImageActivity::class.java).putExtra(FullScreenImageActivity.EXTRA_ARCHIVO_ID, id))
            }
        )
        findViewById<RecyclerView>(R.id.recyclerTecnicos).apply {
            layoutManager = LinearLayoutManager(this@AdminTecnicosActivity)
            this.adapter = adapter
        }

        vm.tecnicos.observe(this) {
            adapter.actualizar(it)
            findViewById<android.view.View>(R.id.tvVacio).visibility = if (it.isEmpty()) android.view.View.VISIBLE else android.view.View.GONE
        }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        vm.cargarTecnicos()
    }

    private fun pedirMotivo(tecnico: TecnicoAdminDto) {
        val etMotivo = EditText(this).apply { hint = "Ej. La foto del DNI no es legible" }
        AlertDialog.Builder(this)
            .setTitle("Rechazar a ${tecnico.nombre}")
            .setMessage("El técnico verá este motivo y podrá subir sus documentos de nuevo.")
            .setView(etMotivo)
            .setPositiveButton("Rechazar") { _, _ -> vm.rechazar(tecnico, etMotivo.text.toString()) }
            .setNegativeButton("Cancelar", null)
            .show()
    }
}
