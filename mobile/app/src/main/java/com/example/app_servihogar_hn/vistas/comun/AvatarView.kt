package com.example.app_servihogar_hn.vistas.comun

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapShader
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.Path
import android.graphics.RectF
import android.graphics.Shader
import android.graphics.drawable.BitmapDrawable
import android.util.AttributeSet
import androidx.appcompat.widget.AppCompatImageView
import androidx.core.content.ContextCompat
import androidx.lifecycle.findViewTreeLifecycleOwner
import androidx.lifecycle.lifecycleScope
import com.example.app_servihogar_hn.R
import com.example.app_servihogar_hn.utilidades.CargadorImagenes
import kotlinx.coroutines.launch

/**
 * Avatar circular reutilizable. Muestra, en este orden:
 *  1. la foto de perfil (descargada con token desde /api/archivos/{id}),
 *  2. el avatar ilustrado elegido (a1..a8, dibujado en la app: no ocupa espacio ni internet),
 *  3. las iniciales del nombre sobre un circulo de color.
 * Opcionalmente dibuja el check azul de "verificado" en la esquina.
 */
class AvatarView @JvmOverloads constructor(
    context: Context, attrs: AttributeSet? = null, defStyle: Int = 0
) : AppCompatImageView(context, attrs, defStyle) {

    private var nombre: String = ""
    private var avatar: String? = null
    private var fotoId: Int? = null
    var verificado: Boolean = false
        set(value) { field = value; invalidate() }

    private val pincel = Paint(Paint.ANTI_ALIAS_FLAG)
    private val trazo = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE; strokeCap = Paint.Cap.ROUND }
    private val texto = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        textAlign = Paint.Align.CENTER
        typeface = try { androidx.core.content.res.ResourcesCompat.getFont(context, R.font.montserrat_bold) } catch (e: Exception) { null }
    }

    /** Datos del usuario. Si hay foto, se descarga en segundo plano. */
    fun mostrar(nombre: String?, avatar: String?, fotoId: Int?, verificado: Boolean = false) {
        this.nombre = nombre.orEmpty()
        this.avatar = avatar
        this.verificado = verificado
        setImageDrawable(null)
        this.fotoId = fotoId
        if (fotoId != null) {
            val dueno = findViewTreeLifecycleOwner()
            if (dueno != null) {
                dueno.lifecycleScope.launch {
                    val bitmap = CargadorImagenes.obtener(fotoId)
                    if (bitmap != null && this@AvatarView.fotoId == fotoId) setImageBitmap(bitmap)
                }
            } else post { if (findViewTreeLifecycleOwner() != null) mostrar(nombre, avatar, fotoId, verificado) }
        }
        invalidate()
    }

    /** Vista previa local (por ejemplo, la foto recien elegida antes de subirla). */
    fun mostrarBitmap(bitmap: Bitmap) {
        fotoId = null
        setImageBitmap(bitmap)
    }

    override fun onDraw(canvas: Canvas) {
        val lado = minOf(width, height).toFloat()
        if (lado <= 0f) return
        val r = lado / 2f
        val bitmap = (drawable as? BitmapDrawable)?.bitmap

        when {
            bitmap != null -> dibujarFoto(canvas, bitmap, lado)
            avatar != null && avatar in AVATARES -> dibujarIlustracion(canvas, AVATARES.indexOf(avatar), lado)
            else -> dibujarIniciales(canvas, lado)
        }

        if (verificado) {
            val rb = r * 0.32f
            val cx = lado - rb
            val cy = lado - rb
            pincel.color = ContextCompat.getColor(context, R.color.superficie)
            canvas.drawCircle(cx, cy, rb + lado * 0.03f, pincel)
            pincel.color = ContextCompat.getColor(context, R.color.marca_clara)
            canvas.drawCircle(cx, cy, rb, pincel)
            trazo.color = Color.WHITE
            trazo.strokeWidth = rb * 0.28f
            val check = Path().apply {
                moveTo(cx - rb * 0.45f, cy)
                lineTo(cx - rb * 0.1f, cy + rb * 0.35f)
                lineTo(cx + rb * 0.45f, cy - rb * 0.35f)
            }
            canvas.drawPath(check, trazo)
        }
    }

    private fun dibujarFoto(canvas: Canvas, bitmap: Bitmap, lado: Float) {
        val escala = lado / minOf(bitmap.width, bitmap.height)
        val matriz = Matrix().apply {
            setScale(escala, escala)
            postTranslate((lado - bitmap.width * escala) / 2f, (lado - bitmap.height * escala) / 2f)
        }
        val shader = BitmapShader(bitmap, Shader.TileMode.CLAMP, Shader.TileMode.CLAMP).apply { setLocalMatrix(matriz) }
        val p = Paint(Paint.ANTI_ALIAS_FLAG).apply { this.shader = shader }
        canvas.drawCircle(lado / 2f, lado / 2f, lado / 2f, p)
    }

    private fun dibujarIniciales(canvas: Canvas, lado: Float) {
        val color = COLORES[(nombre.hashCode() and 0x7fffffff) % COLORES.size]
        pincel.color = color
        canvas.drawCircle(lado / 2f, lado / 2f, lado / 2f, pincel)
        val iniciales = nombre.split(" ").filter { it.isNotBlank() }.take(2).joinToString("") { it.first().uppercase() }
            .ifBlank { "?" }
        texto.color = Color.WHITE
        texto.textSize = lado * 0.38f
        canvas.drawText(iniciales, lado / 2f, lado / 2f - (texto.descent() + texto.ascent()) / 2f, texto)
    }

    /** Avatar ilustrado: fondo, cuerpo, cara, cabello o gorra y sonrisa (escala 0..100). */
    private fun dibujarIlustracion(canvas: Canvas, i: Int, lado: Float) {
        val e = lado / 100f
        canvas.save()
        val circulo = Path().apply { addCircle(lado / 2f, lado / 2f, lado / 2f, Path.Direction.CW) }
        canvas.clipPath(circulo)

        pincel.color = FONDOS[i]
        canvas.drawRect(0f, 0f, lado, lado, pincel)
        pincel.color = CAMISAS[i]
        canvas.drawPath(Path().apply {
            moveTo(18 * e, 100 * e); quadTo(18 * e, 72 * e, 50 * e, 72 * e); quadTo(82 * e, 72 * e, 82 * e, 100 * e); close()
        }, pincel)
        pincel.color = PIELES[i]
        canvas.drawCircle(50 * e, 47 * e, 21 * e, pincel)

        pincel.color = PELO[i]
        when (TIPOS[i]) {
            0 -> canvas.drawPath(Path().apply { // pelo corto
                moveTo(28 * e, 44 * e); quadTo(28 * e, 22 * e, 50 * e, 22 * e); quadTo(72 * e, 22 * e, 72 * e, 44 * e)
                quadTo(62 * e, 33 * e, 50 * e, 33 * e); quadTo(38 * e, 33 * e, 28 * e, 44 * e); close()
            }, pincel)
            1 -> canvas.drawPath(Path().apply { // pelo largo
                moveTo(26 * e, 66 * e); quadTo(22 * e, 22 * e, 50 * e, 22 * e); quadTo(78 * e, 22 * e, 74 * e, 66 * e)
                lineTo(69 * e, 66 * e); quadTo(70 * e, 36 * e, 50 * e, 34 * e); quadTo(30 * e, 36 * e, 31 * e, 66 * e); close()
            }, pincel)
            2 -> { // gorra de tecnico
                pincel.color = ContextCompat.getColor(context, R.color.accion)
                canvas.drawPath(Path().apply {
                    moveTo(29 * e, 41 * e); quadTo(31 * e, 22 * e, 50 * e, 22 * e); quadTo(69 * e, 22 * e, 71 * e, 41 * e); close()
                }, pincel)
                canvas.drawRoundRect(RectF(46 * e, 37 * e, 78 * e, 43 * e), 3 * e, 3 * e, pincel)
            }
            else -> { // mono
                canvas.drawCircle(50 * e, 22 * e, 10 * e, pincel)
                canvas.drawPath(Path().apply {
                    moveTo(29 * e, 42 * e); quadTo(31 * e, 27 * e, 50 * e, 27 * e); quadTo(69 * e, 27 * e, 71 * e, 42 * e)
                    quadTo(61 * e, 35 * e, 50 * e, 35 * e); quadTo(39 * e, 35 * e, 29 * e, 42 * e); close()
                }, pincel)
            }
        }
        pincel.color = Color.parseColor("#1A1410")
        canvas.drawCircle(42.5f * e, 49 * e, 2.2f * e, pincel)
        canvas.drawCircle(57.5f * e, 49 * e, 2.2f * e, pincel)
        trazo.color = Color.parseColor("#1A1410")
        trazo.strokeWidth = 2.2f * e
        canvas.drawPath(Path().apply { moveTo(43 * e, 57 * e); quadTo(50 * e, 62 * e, 57 * e, 57 * e) }, trazo)
        canvas.restore()
    }

    companion object {
        /** Deben coincidir con PerfilReglas.Avatares de la API. */
        val AVATARES = listOf("a1", "a2", "a3", "a4", "a5", "a6", "a7", "a8")

        private val FONDOS = intArrayOf(0xFFB5D4F4.toInt(), 0xFFFAC775.toInt(), 0xFF9FE1CB.toInt(), 0xFFCECBF6.toInt(),
            0xFFF4C0D1.toInt(), 0xFF85B7EB.toInt(), 0xFFFAEEDA.toInt(), 0xFF5DCAA5.toInt())
        private val CAMISAS = intArrayOf(0xFF185FA5.toInt(), 0xFFBA7517.toInt(), 0xFF0F6E56.toInt(), 0xFF534AB7.toInt(),
            0xFF993556.toInt(), 0xFF005691.toInt(), 0xFF854F0B.toInt(), 0xFF085041.toInt())
        private val PIELES = intArrayOf(0xFFF2C9A0.toInt(), 0xFFE9B48A.toInt(), 0xFFC98E62.toInt(), 0xFF8D5A3B.toInt(),
            0xFFF2C9A0.toInt(), 0xFFC98E62.toInt(), 0xFFE9B48A.toInt(), 0xFF8D5A3B.toInt())
        private val PELO = intArrayOf(0xFF2B2420.toInt(), 0xFF5A3A22.toInt(), 0xFF2B2420.toInt(), 0xFF1A1410.toInt(),
            0xFFB9772E.toInt(), 0xFF2B2420.toInt(), 0xFF7A4A28.toInt(), 0xFF1A1410.toInt())
        private val TIPOS = intArrayOf(0, 1, 2, 0, 1, 2, 3, 3)
        private val COLORES = intArrayOf(0xFF005691.toInt(), 0xFF3797DB.toInt(), 0xFF0F6E56.toInt(), 0xFF534AB7.toInt(),
            0xFFBA7517.toInt(), 0xFF993556.toInt())
    }
}
