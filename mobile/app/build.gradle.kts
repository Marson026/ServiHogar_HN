import java.util.Properties

plugins {
    alias(libs.plugins.android.application)
}

// Valores configurables sin tocar el codigo. Se leen de local.properties (que NO se sube a GitHub):
//   api.baseUrl=https://proyectosuthic.lat/v2/
//   google.webClientId=xxxx.apps.googleusercontent.com
//   firebase.appId=1:123:android:abc   firebase.apiKey=...   firebase.projectId=...   firebase.senderId=...
// Identificador de la app (applicationId).
// Debe ser el mismo paquete registrado en Google Cloud (cliente OAuth Android) y en Firebase.
// Los paquetes del codigo Kotlin (namespace) siguen siendo com.example.app_servihogar_hn.
val idAplicacion = "hn.servihogar.app"

val propiedadesLocales = Properties().apply {
    val archivo = rootProject.file("local.properties")
    if (archivo.exists()) archivo.inputStream().use { load(it) }
}
fun propiedad(nombre: String, porDefecto: String = ""): String =
    "\"" + (propiedadesLocales.getProperty(nombre) ?: porDefecto) + "\""

// Datos de Firebase: se leen del google-services.json que se descarga de la consola de Firebase
// (app/google-services.json). Si el archivo no existe, se usan los de local.properties o quedan vacios
// y la app funciona sin notificaciones push.
val firebase: Map<String, String> = run {
    val archivo = file("google-services.json")
    if (!archivo.exists()) return@run emptyMap()
    @Suppress("UNCHECKED_CAST")
    val json = groovy.json.JsonSlurper().parse(archivo) as Map<String, Any?>
    val proyecto = json["project_info"] as Map<String, Any?>
    val cliente = (json["client"] as List<Map<String, Any?>>).firstOrNull {
        ((it["client_info"] as Map<String, Any?>)["android_client_info"] as Map<String, Any?>)["package_name"] == idAplicacion
    }
    if (cliente == null) {
        logger.warn("google-services.json no tiene una app con el paquete $idAplicacion: la app compilara SIN notificaciones push. " +
            "Registra $idAplicacion en Firebase y descarga el google-services.json nuevo.")
        return@run emptyMap()
    }
    mapOf(
        "firebase.appId" to (cliente["client_info"] as Map<String, Any?>)["mobilesdk_app_id"].toString(),
        "firebase.apiKey" to ((cliente["api_key"] as List<Map<String, Any?>>).first()["current_key"]).toString(),
        "firebase.projectId" to proyecto["project_id"].toString(),
        "firebase.senderId" to proyecto["project_number"].toString()
    )
}
fun propiedadFirebase(nombre: String): String = propiedad(nombre, firebase[nombre] ?: "")

android {
    namespace = "com.example.app_servihogar_hn"
    compileSdk {
        version = release(37)
    }

    defaultConfig {
        applicationId = idAplicacion
        minSdk = 24
        targetSdk = 37
        versionCode = 5
        versionName = "3.0"

        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"

        buildConfigField("String", "API_BASE_URL", propiedad("api.baseUrl", "https://proyectosuthic.lat/v2/"))
        // Client ID "Aplicacion web" de Google Cloud (no es secreto; debe coincidir con Google:ClientIds de la API).
        buildConfigField("String", "GOOGLE_WEB_CLIENT_ID", propiedad("google.webClientId",
            "122409666060-obsqtm7i10f005uno1mfn7spgrgb11hm.apps.googleusercontent.com"))
        buildConfigField("String", "FIREBASE_APP_ID", propiedadFirebase("firebase.appId"))
        buildConfigField("String", "FIREBASE_API_KEY", propiedadFirebase("firebase.apiKey"))
        buildConfigField("String", "FIREBASE_PROJECT_ID", propiedadFirebase("firebase.projectId"))
        buildConfigField("String", "FIREBASE_SENDER_ID", propiedadFirebase("firebase.senderId"))
    }

    buildTypes {
        release {
            optimization {
                enable = false
            }
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_11
        targetCompatibility = JavaVersion.VERSION_11
    }
    buildFeatures {
        viewBinding = true
        buildConfig = true
    }
}

dependencies {
    implementation(libs.androidx.activity.ktx)
    implementation(libs.androidx.appcompat)
    implementation(libs.androidx.constraintlayout)
    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.navigation.fragment.ktx)
    implementation(libs.androidx.navigation.ui.ktx)
    implementation(libs.material)
    testImplementation(libs.junit)
    androidTestImplementation(libs.androidx.espresso.core)
    androidTestImplementation(libs.androidx.junit)

    // Retrofit + OkHttp para consumir la API
    implementation("com.squareup.retrofit2:retrofit:2.11.0")
    implementation("com.squareup.retrofit2:converter-gson:2.11.0")
    implementation("com.squareup.okhttp3:logging-interceptor:4.12.0")

    // Corrutinas
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-android:1.9.0")
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-play-services:1.9.0")

    // MVVM: ViewModel + LiveData
    implementation("androidx.lifecycle:lifecycle-viewmodel-ktx:2.8.7")
    implementation("androidx.lifecycle:lifecycle-livedata-ktx:2.8.7")
    implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.8.7")

    implementation("androidx.navigation:navigation-fragment-ktx:2.8.5")
    implementation("androidx.navigation:navigation-ui-ktx:2.8.5")
    implementation("com.google.android.material:material:1.12.0")
    implementation("androidx.swiperefreshlayout:swiperefreshlayout:1.1.0")

    // Fotos (rotacion), GPS y graficas
    implementation("androidx.exifinterface:exifinterface:1.3.7")
    implementation("com.google.android.gms:play-services-location:21.1.0")
    implementation("com.github.PhilJay:MPAndroidChart:v3.1.0")

    // NUEVO: tokens guardados cifrados (AES-256) con EncryptedSharedPreferences
    implementation("androidx.security:security-crypto:1.1.0")

    // NUEVO: inicio de sesion con Google (Credential Manager + Google ID token)
    implementation("androidx.credentials:credentials:1.5.0")
    implementation("androidx.credentials:credentials-play-services-auth:1.5.0")
    implementation("com.google.android.libraries.identity.googleid:googleid:1.1.1")

    // NUEVO: notificaciones push con Firebase Cloud Messaging
    implementation("com.google.firebase:firebase-messaging:24.1.2")

    // Cola sin internet: envia lo pendiente cuando vuelve la conexion
    implementation("androidx.work:work-runtime-ktx:2.10.0")
}
