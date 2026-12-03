package com.example.app_servihogar_hn.vistas.admin

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import com.example.app_servihogar_hn.datos.model.CategoriaDto
import com.example.app_servihogar_hn.datos.model.ReporteDto
import com.example.app_servihogar_hn.datos.model.TecnicoAdminDto
import com.example.app_servihogar_hn.datos.repository.AuthRepository
import com.example.app_servihogar_hn.datos.repository.SolicitudRepository
import com.example.app_servihogar_hn.vistas.comun.BaseViewModel

/** ViewModel del modulo Administrador: tecnicos, categorias y reportes. */
class AdminViewModel : BaseViewModel() {

    private val authRepo = AuthRepository()
    private val repo = SolicitudRepository()

    private val _tecnicos = MutableLiveData<List<TecnicoAdminDto>>()
    val tecnicos: LiveData<List<TecnicoAdminDto>> = _tecnicos

    private val _categorias = MutableLiveData<List<CategoriaDto>>()
    val categorias: LiveData<List<CategoriaDto>> = _categorias

    private val _reportes = MutableLiveData<ReporteDto>()
    val reportes: LiveData<ReporteDto> = _reportes

    fun cargarTecnicos() = ejecutar({ authRepo.obtenerTecnicos() }) { _tecnicos.value = it }

    fun aprobar(tecnico: TecnicoAdminDto) =
        ejecutar({ authRepo.verificarTecnico(tecnico.id, "Aprobado", null) }) {
            avisar("${tecnico.nombre} fue aprobado")
            cargarTecnicos()
        }

    fun rechazar(tecnico: TecnicoAdminDto, motivo: String) {
        if (motivo.isBlank()) return avisar("Escribe el motivo del rechazo")
        ejecutar({ authRepo.verificarTecnico(tecnico.id, "Rechazado", motivo.trim()) }) {
            avisar("${tecnico.nombre} fue rechazado")
            cargarTecnicos()
        }
    }

    fun cargarCategorias() = ejecutar({ repo.listarCategorias(incluirInactivas = true) }) { _categorias.value = it }

    fun crearCategoria(nombre: String, precio: Double?) {
        if (nombre.isBlank() || precio == null || precio <= 0) return avisar("Escribe nombre y un precio mayor a 0")
        ejecutar({ repo.crearCategoria(nombre.trim(), precio) }) {
            avisar("Categoría creada")
            cargarCategorias()
        }
    }

    fun actualizarCategoria(categoria: CategoriaDto) = ejecutar({ repo.actualizarCategoria(categoria) }) {
        avisar("Categoría actualizada")
        cargarCategorias()
    }

    fun desactivarCategoria(categoria: CategoriaDto) = ejecutar({ repo.desactivarCategoria(categoria.id) }) {
        avisar("Categoría desactivada")
        cargarCategorias()
    }

    fun cargarReportes() = ejecutar({ repo.obtenerReportes() }) { _reportes.value = it }
}
