package com.example.app_servihogar_hn.utilidades

import java.text.SimpleDateFormat
import java.util.Locale
import java.util.TimeZone

object DateUtils {
    fun formatear(fechaOriginal: String?): String {
        if (fechaOriginal.isNullOrBlank()) return ""
        return try {
            val parser = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss", Locale.getDefault())
            parser.timeZone = TimeZone.getTimeZone("UTC")
            val date = parser.parse(fechaOriginal)
            val formatter = SimpleDateFormat("dd/MM/yyyy HH:mm", Locale.getDefault())
            if (date != null) formatter.format(date) else fechaOriginal
        } catch (e: Exception) {
            fechaOriginal
        }
    }
}