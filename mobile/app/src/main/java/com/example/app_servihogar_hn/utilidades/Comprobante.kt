package com.example.app_servihogar_hn.utilidades

import android.content.Context
import android.content.Intent
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Typeface
import android.graphics.pdf.PdfDocument
import androidx.core.content.ContextCompat
import androidx.core.content.FileProvider
import androidx.core.graphics.drawable.toBitmap
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.datos.model.Estados
import com.example.app_servihogar_hn.datos.model.SolicitudDetalle
import com.example.app_servihogar_hn.vistas.comun.Ui
import java.io.File

/**
 * Comprobante del servicio en PDF, generado EN EL TELEFONO con los datos que ya muestra la app
 * (no toca la API). Se comparte con cualquier app (WhatsApp, correo, Drive...).
 * No es una factura fiscal: lo dice el propio documento.
 */
object Comprobante {

    private const val ANCHO = 595   // A4 en puntos
    private const val ALTO = 842

    fun generar(context: Context, d: SolicitudDetalle): File {
        val pdf = PdfDocument()
        val pagina = pdf.startPage(PdfDocument.PageInfo.Builder(ANCHO, ALTO, 1).create())
        dibujar(context, pagina.canvas, d)
        pdf.finishPage(pagina)

        val carpeta = File(context.cacheDir, "comprobantes").apply { mkdirs() }
        val archivo = File(carpeta, "ServiHogar_comprobante_${d.id}.pdf")
        archivo.outputStream().use { pdf.writeTo(it) }
        pdf.close()
        return archivo
    }

    fun compartir(context: Context, archivo: File) {
        val uri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", archivo)
        val intent = Intent(Intent.ACTION_SEND)
            .setType("application/pdf")
            .putExtra(Intent.EXTRA_STREAM, uri)
            .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        context.startActivity(Intent.createChooser(intent, "Compartir comprobante"))
    }

    private fun dibujar(context: Context, c: Canvas, d: SolicitudDetalle) {
        val azul = Color.parseColor("#005691")
        val gris = Color.parseColor("#5F6F82")
        val texto = Color.parseColor("#16324F")
        val titulo = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = azul; textSize = 22f; typeface = Typeface.DEFAULT_BOLD }
        val etiqueta = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = gris; textSize = 11f }
        val valor = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = texto; textSize = 13f }
        val linea = Paint().apply { color = Color.parseColor("#DCE4EE"); strokeWidth = 1f }

        // Encabezado con el logo
        ContextCompat.getDrawable(context, R.drawable.ic_logo)?.toBitmap(64, 64)?.let { c.drawBitmap(it, 40f, 36f, null) }
        c.drawText("ServiHogar HN", 116f, 64f, titulo)
        c.drawText("Reparaciones confiables en Honduras", 116f, 84f, etiqueta)
        c.drawText("Comprobante de servicio", 40f, 140f, titulo.apply { textSize = 18f })
        c.drawText("No. SH-${d.fechaCreacion.take(4)}-${d.id.toString().padStart(4, '0')}", 40f, 160f, etiqueta)
        c.drawLine(40f, 175f, ANCHO - 40f, 175f, linea)

        val aceptada = d.ofertas.firstOrNull { it.aceptada }
        val filas = listOf(
            "Servicio" to Ui.nombreCategoria(d.categoria),
            "Estado" to Estados.texto(d.estado),
            "Fecha de la solicitud" to DateUtils.formatear(d.fechaCreacion),
            "Finalizado" to (d.historial.lastOrNull { it.estado == Estados.FINALIZADA }?.let { DateUtils.formatear(it.fecha) } ?: "—"),
            "Cliente" to d.nombreCliente,
            "Técnico" to (d.nombreTecnico ?: "—"),
            "Tiempo estimado" to (aceptada?.let { Textos.duracion(it.tiempoEstimado) } ?: "—")
        )
        var y = 205f
        filas.forEach { (k, v) ->
            c.drawText(k, 40f, y, etiqueta)
            c.drawText(v, 200f, y, valor)
            y += 24f
        }

        y += 6f
        c.drawText("Descripción del problema", 40f, y, etiqueta); y += 18f
        envolver(d.descripcion, valor, ANCHO - 80f).forEach { c.drawText(it, 40f, y, valor); y += 18f }
        d.notasTecnico?.let {
            y += 8f
            c.drawText("Notas del técnico", 40f, y, etiqueta); y += 18f
            envolver(it, valor, ANCHO - 80f).forEach { l -> c.drawText(l, 40f, y, valor); y += 18f }
        }

        y += 14f
        c.drawLine(40f, y, ANCHO - 40f, y, linea); y += 30f
        c.drawText("Total acordado", 40f, y, valor.apply { textSize = 15f; typeface = Typeface.DEFAULT_BOLD })
        c.drawText(aceptada?.let { "L %.2f".format(it.precio) } ?: "—", ANCHO - 160f, y, valor)
        y += 26f
        d.resena?.let { c.drawText("Calificación del cliente: " + "★".repeat(it.calificacion), 40f, y, etiqueta.apply { textSize = 12f }) }

        val pie = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = gris; textSize = 10f }
        c.drawText("Este comprobante resume el servicio coordinado en la app. No es una factura fiscal.", 40f, ALTO - 60f, pie)
        c.drawText("El pago se acuerda directamente entre el cliente y el técnico.", 40f, ALTO - 46f, pie)
    }

    private fun envolver(texto: String, p: Paint, ancho: Float): List<String> {
        val lineas = mutableListOf<String>()
        var actual = ""
        texto.split(" ").forEach { palabra ->
            val prueba = if (actual.isEmpty()) palabra else "$actual $palabra"
            if (p.measureText(prueba) > ancho && actual.isNotEmpty()) { lineas += actual; actual = palabra } else actual = prueba
        }
        if (actual.isNotEmpty()) lineas += actual
        return lineas.take(8)
    }
}
