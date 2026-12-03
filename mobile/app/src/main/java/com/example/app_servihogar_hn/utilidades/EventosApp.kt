package com.example.app_servihogar_hn.utilidades

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import com.example.app_servihogar_hn.vistas.comun.Evento

/**
 * Avisos internos de la app. Cuando llega una notificacion push con la app abierta
 * (nueva oferta, cambio de estado, mensaje...), las pantallas abiertas se recargan solas.
 */
object EventosApp {
    private val _cambio = MutableLiveData<Evento<Int?>>()

    /** Id de la solicitud que cambio (o null si no se sabe). */
    val cambio: LiveData<Evento<Int?>> = _cambio

    fun avisarCambio(solicitudId: Int?) = _cambio.postValue(Evento(solicitudId))
}
