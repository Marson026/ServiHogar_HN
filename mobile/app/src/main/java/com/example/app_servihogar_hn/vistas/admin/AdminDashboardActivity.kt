package com.example.app_servihogar_hn.vistas.admin

import android.os.Bundle
import android.view.View
import android.widget.TextView
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.ReporteDto
import com.example.app_servihogar_hn.vistas.comun.Ui
import com.github.mikephil.charting.charts.BarChart
import com.github.mikephil.charting.charts.PieChart
import com.github.mikephil.charting.components.XAxis
import com.github.mikephil.charting.data.BarData
import com.github.mikephil.charting.data.BarDataSet
import com.github.mikephil.charting.data.BarEntry
import com.github.mikephil.charting.data.PieData
import com.github.mikephil.charting.data.PieDataSet
import com.github.mikephil.charting.data.PieEntry
import com.github.mikephil.charting.formatter.IndexAxisValueFormatter

/**
 * Reportes del administrador (GET /api/admin/reportes/resumen) con graficas MPAndroidChart.
 * Los colores de texto y graficas salen del tema, asi se leen en modo claro y oscuro.
 */
class AdminDashboardActivity : AppCompatActivity() {

    private val vm: AdminViewModel by viewModels()
    private val texto by lazy { Ui.color(this, R.color.texto) }
    private val paleta by lazy {
        listOf(R.color.marca, R.color.accion, R.color.exito, R.color.error, R.color.marca_clara, R.color.alerta).map { Ui.color(this, it) }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_admin_dashboard)
        Ui.barra(this, "Reportes", "Resumen general de la plataforma")

        listOf(R.id.pieSolicitudes, R.id.pieFinalizadas).forEach { id ->
            findViewById<PieChart>(id).apply {
                setEntryLabelColor(texto)
                setEntryLabelTextSize(12f)
                legend.textColor = texto
                description.isEnabled = false
                setHoleColor(Ui.color(this@AdminDashboardActivity, R.color.superficie))
                holeRadius = 55f
                transparentCircleRadius = 0f
                setCenterTextColor(texto)
            }
        }
        listOf(R.id.barUsuarios, R.id.barCategorias).forEach { id ->
            findViewById<BarChart>(id).apply {
                legend.isEnabled = false
                xAxis.textColor = texto
                xAxis.position = XAxis.XAxisPosition.BOTTOM
                xAxis.granularity = 1f
                xAxis.setDrawGridLines(false)
                axisLeft.textColor = texto
                axisLeft.gridColor = Ui.color(this@AdminDashboardActivity, R.color.borde)
                axisLeft.axisMinimum = 0f
                axisRight.isEnabled = false
                description.isEnabled = false
                setFitBars(true)
            }
        }

        vm.reportes.observe(this) { dibujar(it) }
        vm.mensaje.observe(this) { it.consumir()?.let { msg -> Ui.aviso(this, msg, "Reintentar") { vm.cargarReportes() } } }
        vm.cargarReportes()
    }

    private fun metrica(id: Int, valor: String, etiqueta: String) {
        val v = findViewById<View>(id)
        v.findViewById<TextView>(R.id.tvValor).text = valor
        v.findViewById<TextView>(R.id.tvEtiqueta).text = etiqueta
    }

    private fun dibujar(r: ReporteDto) {
        metrica(R.id.metricaSolicitudes, r.totalSolicitudes.toString(), "Solicitudes")
        metrica(R.id.metricaTecnicos, r.totalTecnicos.toString(),
            if (r.tecnicosPendientes > 0) "Técnicos · ${r.tecnicosPendientes} por verificar" else "Técnicos")
        metrica(R.id.metricaIngresos, "L %,.0f".format(r.ingresosTotales), "Ingresos (servicios finalizados)")
        metrica(R.id.metricaCalificacion, r.calificacionPromedio?.let { "★ %.1f".format(it) } ?: "—", "Calificación promedio")
        findViewById<TextView>(R.id.tvResumenIngresos).text =
            "${r.totalClientes} clientes · ${r.solicitudesPendientes} solicitudes pendientes · ${r.solicitudesEnProceso} en curso"

        findViewById<PieChart>(R.id.pieSolicitudes).apply {
            data = PieData(PieDataSet(listOf(
                PieEntry(r.solicitudesPendientes.toFloat(), "Pendientes"),
                PieEntry(r.solicitudesEnProceso.toFloat(), "En curso"),
                PieEntry(r.solicitudesFinalizadas.toFloat(), "Finalizadas"),
                PieEntry(r.solicitudesCanceladas.toFloat(), "Canceladas")
            ).filter { it.value > 0 }, "").apply {
                colors = paleta
                valueTextColor = Ui.color(this@AdminDashboardActivity, R.color.blanco)
                valueTextSize = 12f
                sliceSpace = 2f
            })
            centerText = "${r.totalSolicitudes}\nsolicitudes"
            animateY(600)
            invalidate()
        }
        findViewById<BarChart>(R.id.barUsuarios).apply {
            data = BarData(BarDataSet(listOf(
                BarEntry(0f, r.totalClientes.toFloat()),
                BarEntry(1f, r.totalTecnicos.toFloat()),
                BarEntry(2f, r.tecnicosPendientes.toFloat())
            ), "").apply { colors = paleta.take(3); valueTextColor = texto; valueTextSize = 12f })
            xAxis.valueFormatter = IndexAxisValueFormatter(listOf("Clientes", "Técnicos", "Por verificar"))
            animateY(600)
            invalidate()
        }
        findViewById<PieChart>(R.id.pieFinalizadas).apply {
            val restantes = (r.totalSolicitudes - r.solicitudesFinalizadas).coerceAtLeast(0)
            data = PieData(PieDataSet(listOf(
                PieEntry(r.solicitudesFinalizadas.toFloat(), "Finalizadas"),
                PieEntry(restantes.toFloat(), "Restantes")
            ).filter { it.value > 0 }, "").apply {
                colors = listOf(Ui.color(this@AdminDashboardActivity, R.color.exito), Ui.color(this@AdminDashboardActivity, R.color.borde))
                valueTextColor = texto
                valueTextSize = 12f
            })
            val porcentaje = if (r.totalSolicitudes > 0) r.solicitudesFinalizadas * 100 / r.totalSolicitudes else 0
            centerText = "$porcentaje%"
            animateY(600)
            invalidate()
        }
        findViewById<BarChart>(R.id.barCategorias).apply {
            val categorias = r.solicitudesPorCategoria
            data = BarData(BarDataSet(categorias.mapIndexed { i, c -> BarEntry(i.toFloat(), c.cantidad.toFloat()) }, "")
                .apply { colors = paleta; valueTextColor = texto; valueTextSize = 12f })
            xAxis.valueFormatter = IndexAxisValueFormatter(categorias.map { Ui.nombreCategoria(it.categoria) })
            xAxis.labelRotationAngle = -25f
            animateY(600)
            invalidate()
        }
    }
}
