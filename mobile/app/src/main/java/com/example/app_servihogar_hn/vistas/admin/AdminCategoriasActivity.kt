package com.example.app_servihogar_hn.vistas.admin

import androidx.appcompat.app.AlertDialog
import android.os.Bundle
import android.text.InputType
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.example.app_servihogar_hn.datos.model.CategoriaDto

/** Gestion de categorias: crear, editar precio/nombre y activar/desactivar. */
class AdminCategoriasActivity : AppCompatActivity() {

    private val vm: AdminViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_admin_categorias)
        Ui.barra(this, "Categorías de servicio")

        val etNombre = findViewById<EditText>(R.id.etNuevaCategoria)
        val etPrecio = findViewById<EditText>(R.id.etPrecioBase)

        val adapter = CategoriaAdminAdapter(
            onEditar = { editar(it) },
            onCambiarEstado = { c ->
                // Desactivar se confirma: los clientes dejan de verla al crear solicitudes.
                if (c.activa) AlertDialog.Builder(this)
                    .setTitle("Desactivar \"${c.nombre}\"")
                    .setMessage("Los clientes ya no podrán elegir esta categoría. Las solicitudes existentes no cambian.")
                    .setPositiveButton("Desactivar") { _, _ -> vm.desactivarCategoria(c) }
                    .setNegativeButton("Cancelar", null)
                    .show()
                else vm.actualizarCategoria(c.copy(activa = true))
            }
        )
        findViewById<RecyclerView>(R.id.recyclerCategorias).apply {
            layoutManager = LinearLayoutManager(this@AdminCategoriasActivity)
            this.adapter = adapter
        }

        findViewById<Button>(R.id.btnAgregarCategoria).setOnClickListener {
            vm.crearCategoria(etNombre.text.toString(), etPrecio.text.toString().toDoubleOrNull())
            etNombre.text.clear()
            etPrecio.text.clear()
        }

        vm.categorias.observe(this) { adapter.actualizar(it) }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg) } }
        vm.cargarCategorias()
    }

    private fun editar(categoria: CategoriaDto) {
        val layout = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(48, 24, 48, 0) }
        val etNombre = EditText(this).apply { setText(categoria.nombre); hint = "Nombre" }
        val etPrecio = EditText(this).apply {
            setText(categoria.precioBase.toString())
            hint = "Precio base"
            inputType = InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_FLAG_DECIMAL
        }
        layout.addView(etNombre)
        layout.addView(etPrecio)

        AlertDialog.Builder(this)
            .setTitle("Editar categoría")
            .setView(layout)
            .setPositiveButton("Guardar") { _, _ ->
                val precio = etPrecio.text.toString().toDoubleOrNull()
                if (precio == null || precio <= 0 || etNombre.text.isBlank()) {
                    Ui.aviso(this, "Escribe un nombre y un precio mayor a 0")
                } else {
                    vm.actualizarCategoria(categoria.copy(nombre = etNombre.text.toString().trim(), precioBase = precio))
                }
            }
            .setNegativeButton("Cancelar", null)
            .show()
    }
}
