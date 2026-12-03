package com.example.app_servihogar_hn.utilidades

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Matrix
import android.net.Uri
import android.util.LruCache
import android.widget.ImageView
import androidx.exifinterface.media.ExifInterface
import com.example.app_servihogar_hn.datos.remote.RetrofitClient
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.MultipartBody
import okhttp3.RequestBody.Companion.toRequestBody
import java.io.ByteArrayOutputStream

/**
 * Utilidades de fotos. Antes este codigo estaba copiado en CrearSolicitudActivity y en
 * DetalleSolicitudActivity; ahora esta en un solo lugar.
 */
object Imagenes {

    private const val LADO_MAXIMO = 1600

    /** Lee la foto, corrige la rotacion (EXIF), la reduce y la comprime en JPEG. */
    fun prepararJpeg(context: Context, uri: Uri): ByteArray? {
        val original = context.contentResolver.openInputStream(uri)?.use { BitmapFactory.decodeStream(it) } ?: return null
        val rotada = corregirRotacion(context, uri, original)
        val escala = minOf(1f, LADO_MAXIMO.toFloat() / maxOf(rotada.width, rotada.height))
        val final = if (escala < 1f) {
            Bitmap.createScaledBitmap(rotada, (rotada.width * escala).toInt(), (rotada.height * escala).toInt(), true)
        } else rotada

        return ByteArrayOutputStream().use { salida ->
            final.compress(Bitmap.CompressFormat.JPEG, 80, salida)
            salida.toByteArray()
        }
    }

    /** Convierte los bytes en una parte multipart/form-data para Retrofit. */
    fun parte(campo: String, bytes: ByteArray, nombre: String = "foto.jpg"): MultipartBody.Part =
        MultipartBody.Part.createFormData(campo, nombre, bytes.toRequestBody("image/jpeg".toMediaType()))

    private fun corregirRotacion(context: Context, uri: Uri, bitmap: Bitmap): Bitmap {
        return try {
            val orientacion = context.contentResolver.openInputStream(uri)?.use {
                ExifInterface(it).getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL)
            } ?: return bitmap

            val grados = when (orientacion) {
                ExifInterface.ORIENTATION_ROTATE_90 -> 90f
                ExifInterface.ORIENTATION_ROTATE_180 -> 180f
                ExifInterface.ORIENTATION_ROTATE_270 -> 270f
                else -> return bitmap
            }
            Bitmap.createBitmap(bitmap, 0, 0, bitmap.width, bitmap.height, Matrix().apply { postRotate(grados) }, true)
        } catch (e: Exception) {
            bitmap
        }
    }
}

/**
 * Descarga las fotos desde GET /api/archivos/{id} (con token, porque son privadas)
 * y las guarda en una cache en memoria para no descargarlas dos veces.
 */
object CargadorImagenes {

    private val cache = object : LruCache<Int, Bitmap>(20 * 1024 * 1024) {
        override fun sizeOf(key: Int, value: Bitmap) = value.byteCount
    }

    suspend fun obtener(archivoId: Int): Bitmap? {
        cache.get(archivoId)?.let { return it }
        return withContext(Dispatchers.IO) {
            try {
                val respuesta = RetrofitClient.api().descargarArchivo(archivoId)
                val bytes = respuesta.body()?.bytes() ?: return@withContext null
                BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.also { cache.put(archivoId, it) }
            } catch (e: Exception) {
                null
            }
        }
    }

    fun cargar(scope: CoroutineScope, archivoId: Int, destino: ImageView) {
        scope.launch {
            obtener(archivoId)?.let { destino.setImageBitmap(it) }
        }
    }
}
