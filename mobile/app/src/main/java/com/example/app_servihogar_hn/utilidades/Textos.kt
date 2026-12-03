package com.example.app_servihogar_hn.utilidades

/**
 * Textos para MOSTRAR en pantalla (con tildes).
 * Los valores que viajan a la API ("Cliente", "Tecnico", "EnCamino"...) no se cambian:
 * solo se traducen aqui al momento de dibujarlos.
 */
object Textos {

    fun rol(rol: String?) = when (rol) {
        "Tecnico" -> "Técnico"
        "Admin" -> "Administrador"
        "Cliente" -> "Cliente"
        else -> rol ?: ""
    }

    /** "02:30" (formato de la API) -> "2 h 30 min". */
    fun duracion(hhmm: String?): String {
        if (hhmm.isNullOrBlank()) return ""
        val partes = hhmm.split(":")
        val horas = partes.getOrNull(0)?.toIntOrNull() ?: return hhmm
        val minutos = partes.getOrNull(1)?.toIntOrNull() ?: 0
        return when {
            horas == 0 -> "$minutos min"
            minutos == 0 -> "$horas h"
            else -> "$horas h $minutos min"
        }
    }

    /** Horas y minutos elegidos en pantalla -> "hh:mm" que espera la API. */
    fun aHhMm(horas: Int, minutos: Int) = "%02d:%02d".format(horas, minutos)
}
