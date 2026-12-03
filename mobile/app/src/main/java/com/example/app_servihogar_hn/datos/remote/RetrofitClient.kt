package com.example.app_servihogar_hn.datos.remote

import com.example.app_servihogar_hn.BuildConfig
import okhttp3.OkHttpClient
import okhttp3.logging.HttpLoggingInterceptor
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import java.util.concurrent.TimeUnit

object RetrofitClient {

    // La URL sale de local.properties (api.baseUrl). Por defecto: el servidor en AWS.
    private val BASE_URL = BuildConfig.API_BASE_URL

    private val api: ApiService by lazy { crear(conAutenticacion = true) }
    private val apiSimple: ApiService by lazy { crear(conAutenticacion = false) }

    fun api(): ApiService = api

    /** Cliente sin interceptor ni authenticator: lo usa TokenAuthenticator para el /refresh. */
    fun apiSinAutenticacion(): ApiService = apiSimple

    private fun crear(conAutenticacion: Boolean): ApiService {
        val builder = OkHttpClient.Builder()
            .connectTimeout(30, TimeUnit.SECONDS)
            .readTimeout(30, TimeUnit.SECONDS)
            .writeTimeout(60, TimeUnit.SECONDS)

        if (conAutenticacion) {
            builder.addInterceptor(AuthInterceptor())
            builder.authenticator(TokenAuthenticator())
        }

        // El log de peticiones solo existe en DEBUG y nunca muestra el header Authorization.
        if (BuildConfig.DEBUG) {
            builder.addInterceptor(HttpLoggingInterceptor().apply {
                level = HttpLoggingInterceptor.Level.BASIC
                redactHeader("Authorization")
            })
        }

        return Retrofit.Builder()
            .baseUrl(BASE_URL)
            .client(builder.build())
            .addConverterFactory(GsonConverterFactory.create())
            .build()
            .create(ApiService::class.java)
    }
}
