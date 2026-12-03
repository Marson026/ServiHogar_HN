package com.example.app_servihogar_hn.vistas.comun

import android.app.Activity
import android.text.InputFilter
import android.text.InputType
import android.view.View
import android.widget.LinearLayout
import android.widget.RadioButton
import android.widget.RadioGroup
import androidx.appcompat.app.AlertDialog
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout

/** Dialogos reutilizables: pedir un motivo (cancelar, retirarse) o describir un problema. */
object Dialogos {

    /**
     * Lista de motivos frecuentes + "Otro" con texto libre. El motivo es obligatorio
     * (la API exige entre 5 y 300 caracteres). El dialogo no se cierra si falta.
     */
    fun pedirMotivo(activity: Activity, titulo: String, mensaje: String, opciones: List<String>,
                    textoBoton: String, alAceptar: (String) -> Unit) {
        val todas = opciones + "Otro motivo"
        val grupo = RadioGroup(activity)
        todas.forEachIndexed { i, texto ->
            grupo.addView(RadioButton(activity).apply { id = View.generateViewId(); text = texto; tag = i })
        }
        val capa = TextInputLayout(activity, null, com.google.android.material.R.attr.textInputOutlinedStyle).apply {
            hint = "Escribe el motivo"
            isCounterEnabled = true
            counterMaxLength = 300
            visibility = View.GONE
        }
        val campo = TextInputEditText(capa.context).apply {
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_SENTENCES or InputType.TYPE_TEXT_FLAG_MULTI_LINE
            filters = arrayOf(InputFilter.LengthFilter(300))
        }
        capa.addView(campo)
        grupo.setOnCheckedChangeListener { g, id ->
            val i = g.findViewById<RadioButton>(id)?.tag as? Int
            capa.visibility = if (i == todas.lastIndex) View.VISIBLE else View.GONE
        }
        val contenedor = LinearLayout(activity).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(Ui.dp(activity, 20f), Ui.dp(activity, 4f), Ui.dp(activity, 20f), 0)
            addView(grupo)
            addView(capa)
        }
        val dialogo = AlertDialog.Builder(activity)
            .setTitle(titulo)
            .setMessage(mensaje)
            .setView(contenedor)
            .setPositiveButton(textoBoton, null)
            .setNegativeButton("Volver", null)
            .create()
        dialogo.setOnShowListener {
            dialogo.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener {
                val elegido = grupo.findViewById<RadioButton>(grupo.checkedRadioButtonId)?.tag as? Int
                val motivo = when (elegido) {
                    null -> return@setOnClickListener Ui.aviso(activity, "Elige un motivo")
                    todas.lastIndex -> campo.text?.toString()?.trim().orEmpty()
                    else -> todas[elegido]
                }
                if (motivo.length < 5) { capa.error = "Escribe al menos 5 caracteres"; return@setOnClickListener }
                dialogo.dismiss()
                alAceptar(motivo)
            }
        }
        dialogo.show()
    }

    /** Texto libre obligatorio (por ejemplo, describir el problema del trabajo). */
    fun pedirTexto(activity: Activity, titulo: String, mensaje: String, pista: String, minimo: Int, maximo: Int,
                   textoBoton: String, alAceptar: (String) -> Unit) {
        val capa = TextInputLayout(activity, null, com.google.android.material.R.attr.textInputOutlinedStyle).apply {
            hint = pista
            isCounterEnabled = true
            counterMaxLength = maximo
        }
        val campo = TextInputEditText(capa.context).apply {
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_SENTENCES or InputType.TYPE_TEXT_FLAG_MULTI_LINE
            filters = arrayOf(InputFilter.LengthFilter(maximo))
            minLines = 3
        }
        capa.addView(campo)
        val contenedor = LinearLayout(activity).apply {
            setPadding(Ui.dp(activity, 20f), Ui.dp(activity, 4f), Ui.dp(activity, 20f), 0)
            addView(capa, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT))
        }
        val dialogo = AlertDialog.Builder(activity)
            .setTitle(titulo).setMessage(mensaje).setView(contenedor)
            .setPositiveButton(textoBoton, null).setNegativeButton("Volver", null).create()
        dialogo.setOnShowListener {
            dialogo.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener {
                val texto = campo.text?.toString()?.trim().orEmpty()
                if (texto.length < minimo) { capa.error = "Escribe al menos $minimo caracteres"; return@setOnClickListener }
                dialogo.dismiss()
                alAceptar(texto)
            }
        }
        dialogo.show()
    }
}
