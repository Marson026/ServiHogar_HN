# ServiHogar HN

Plataforma para contratar servicios técnicos a domicilio en Honduras (fontanería, electricidad, aire acondicionado, carpintería y línea blanca).

| Carpeta | Contenido |
|---|---|
| `api/` | API REST en **ASP.NET Core 10 + SQLite**, Arquitectura Limpia (Domain, Application, Infrastructure, Api) |
| `api/tests/` | Pruebas unitarias **xUnit + Moq** (149 casos) |
| `api/postman/` | Colección y entorno de **Postman** |
| `mobile/` | App **Android** (Kotlin, MVVM, Retrofit/OkHttp), paquete `hn.servihogar.app`, versión 3.0 |

**En línea:** API `https://proyectosuthic.lat/v2/` · Swagger `/v2/swagger` · Privacidad `/v2/privacidad` · Eliminar cuenta `/v2/eliminar-cuenta`.



## Descargar e instalar la app

- **APK:** [`apk/ServiHogar_HN_v3.0.apk`](apk/ServiHogar_HN_v3.0.apk) (versión 3.0, conectada a `https://proyectosuthic.lat/v2/`).
- Descargar app en playstore:https://play.google.com/store/apps/details?id=hn.servihogar.app
- En el teléfono: abrir el archivo → permitir "Instalar apps de origen desconocido" → Instalar.
- Usuarios de prueba: ver la sección 3 (en el servidor, las contraseñas son las definidas con `Seed__PasswordPruebas` y `Seed__PasswordAdmin`).

## Documentación

| Archivo | Contenido |
|---|---|
| [`documentacion/Documentacion_ServiHogar_HN.pdf`](documentacion/Documentacion_ServiHogar_HN.pdf) | Todo lo realizado, arquitectura, requisitos y dónde están en el código, código clave explicado, configuración y pruebas |

> `mobile/app/google-services.json` no se incluye en el repositorio: descárguenlo de Firebase y pónganlo en `mobile/app/` para tener notificaciones push.

---

## 1. Arquitectura

```
App Android (MVVM)                         API REST (Clean Architecture)                      Datos
┌─────────────────────────┐  HTTPS + JWT   ┌──────────────────────────────────────────────┐   ┌──────────┐
│ Activity (vista)        │ ─────────────► │ Api: Controllers, GlobalExceptionHandler      │   │ SQLite   │
│   ↓ observa LiveData    │                │   ↓                                            │   │ (EF Core)│
│ ViewModel               │                │ Application: Servicios (casos de uso), DTOs,  │   └──────────┘
│   ↓                     │                │   interfaces de repositorios                   │   ┌──────────┐
│ Repository              │                │   ↓                                            │   │ Archivos │
│   ↓                     │                │ Domain: Entidades y reglas (sin dependencias)  │   │ (fotos)  │
│ Retrofit + OkHttp       │                │   ↑ implementa interfaces                      │   └──────────┘
│  (Interceptor Bearer +  │                │ Infrastructure: EF Core, repositorios, JWT,    │   Google (id_token)
│   Authenticator refresh)│                │   bcrypt, SMTP, Google, Firebase, archivos     │   Firebase (push)
└─────────────────────────┘                └──────────────────────────────────────────────┘
```

Las dependencias siempre apuntan hacia el **Dominio**: `Api → Application → Domain` e `Infrastructure → Application → Domain`.

## 2. Ejecutar la API en local

Requisitos: .NET SDK 10.

```powershell
cd api
$env:Jwt__Key = "una-clave-aleatoria-de-al-menos-32-caracteres-123456"
dotnet run --project src/ServiHogar.Api --launch-profile http
```

- Swagger: <http://localhost:5057/swagger> (botón **Authorize** → pegar el `accessToken`).
- Al arrancar, la API **aplica las migraciones** y carga los **datos iniciales** (5 categorías, usuarios de prueba y 3 solicitudes de ejemplo en Tegucigalpa).
- Sin SMTP configurado, los códigos de verificación y las claves temporales aparecen en la consola de la API.

Todas las variables están en [`api/.env.example`](api/.env.example). ASP.NET lee `Seccion__Clave` como `Seccion:Clave`. En IIS se configuran en `web.config` dentro de `<environmentVariables>`, o como variables del sistema.

## 3. Usuarios de prueba (desarrollo)

Se crean con el *seed* usando las contraseñas de `appsettings.Development.json`. En el servidor se definen con `Seed__PasswordAdmin` y `Seed__PasswordPruebas`.

| Rol | Correo | Contraseña (desarrollo) |
|---|---|---|
| Administrador | `admin@servihogar.hn` | `` |
| Cliente | `cliente@servihogar.hn` | `` |
| Técnico verificado | `tecnico@servihogar.hn` | `` |
| Técnico pendiente | `tecnico.pendiente@servihogar.hn` | `` |

> Cambien estas contraseñas en el servidor público usando las variables de entorno.

## 4. Pruebas

```powershell
cd api
dotnet test
```

**Postman:** importar `postman/ServiHogar.postman_collection.json` y el entorno `ServiHogar-AWS.postman_environment.json`. En *Settings → Working directory* elegir la carpeta `postman/` (allí están las imágenes de ejemplo). Ejecutar con **Run collection**: son 65 peticiones en 8 carpetas, con aserciones de código HTTP, incluidas respuestas 401, 403 y 409 de las reglas del servicio.

## 5. App Android

Abrir `mobile` en Android Studio (crea `local.properties` con la ruta del SDK). Valores opcionales en `local.properties`, que no se sube a GitHub:

```properties
api.baseUrl=https://proyectosuthic.lat/v2/
google.webClientId=XXXX.apps.googleusercontent.com
```

- Por defecto la app usa la API publicada en `https://proyectosuthic.lat/v2/`.
- Firebase se configura con `mobile/app/google-services.json` (debe incluir el paquete `hn.servihogar.app`). Sin él, la app compila sin notificaciones push.
- Para probar contra la API local desde el emulador: `api.baseUrl=http://10.0.2.2:5057/`. `network_security_config.xml` solo permite HTTP hacia esa dirección; todo lo demás usa HTTPS.

## 6. Configuración externa pendiente (requiere las cuentas del equipo)

1. **Google Cloud Console** → Credenciales → crear dos IDs de cliente OAuth:
   - **Android**: paquete `hn.servihogar.app` + SHA‑1 de la llave con la que se firma el APK.
   - **Aplicación web**: su Client ID va en `Google__ClientIds__0` (API) y en `google.webClientId` (app).
2. **Firebase Console** → agregar la app Android:
   - Copiar `appId`, `apiKey`, `projectId` y `senderId` a `local.properties`.
   - Generar la clave de la *cuenta de servicio* y poner su ruta en `Firebase__CredencialesRuta`.
3. **Gmail** → crear una *contraseña de aplicación* → `Correo__Usuario` / `Correo__Password`.
4. **Servidor AWS** → publicar la API nueva y definir las variables:

```powershell
dotnet publish src/ServiHogar.Api -c Release -o publish
```

## 7. Funciones destacadas

- **Cliente:** registro con código o Google, solicitud con fotos y GPS, comparación de ofertas, seguimiento con línea de tiempo y push, chat, "¿El trabajo quedó bien?", calificación, comprobante PDF, cancelar con motivo, volver a publicar solicitudes vencidas.
- **Técnico:** documentos de verificación, solicitudes cercanas, enviar / editar / retirar ofertas, avanzar estados, foto obligatoria para finalizar, "No podré asistir", resumen de trabajos y ganancias.
- **Administrador:** verificar técnicos, categorías, reportes con gráficas y aviso de problemas reportados.
- **Experiencia:** modo claro y oscuro, recarga automática, datos guardados que se muestran al instante y cola de envíos sin internet (WorkManager).
- **Automático en el servidor (cada 15 min):** vencimiento a 7 días y recordatorios (ofertas sin elegir, calificar, ponerse en camino).

## 8. Endpoints principales

| Método | Ruta | Rol |
|---|---|---|
| POST | `/api/auth/register`, `/verify-email`, `/resend-code`, `/login`, `/refresh`, `/forgot-password`, `/reset-password`, `/google` | Público |
| POST | `/api/auth/logout` · GET `/api/auth/me` | Autenticado |
| GET | `/api/categorias` | Público |
| POST/PUT/DELETE | `/api/categorias` | Admin |
| GET | `/api/solicitudes` (paginado) · GET `/api/solicitudes/{id}` | Autenticado (según rol) |
| POST | `/api/solicitudes` (multipart con fotos) | Cliente |
| GET | `/api/solicitudes/cercanas?lat=&lng=&radioKm=` | Técnico |
| POST | `/api/solicitudes/{id}/ofertas` | Técnico **verificado** (403 si no) |
| POST | `/api/ofertas/{id}/aceptar` | Cliente dueño |
| POST | `/api/solicitudes/{id}/cancelar` (con motivo) · `/republicar` | Cliente dueño / Admin |
| PUT/DELETE | `/api/ofertas/{id}` (editar o retirar) | Técnico dueño de la oferta |
| POST | `/api/servicios/{id}/retirarse` (con motivo) | Técnico asignado |
| POST | `/api/servicios/{id}/conformidad` | Cliente dueño |
| GET/PUT | `/api/auth/me` · POST/DELETE `/api/auth/me/foto` · POST `/api/auth/cambiar-password` · DELETE `/api/auth/me` | Autenticado |
| GET | `/api/tecnicos/{id}/perfil` · `/api/tecnicos/me/resumen` · `/api/tecnicos/me/ofertas` | Autenticado / Técnico |
| GET/POST | `/api/solicitudes/{id}/mensajes` | Cliente y técnico asignado |
| PATCH | `/api/servicios/{id}/estado` | Técnico asignado |
| POST | `/api/servicios/{id}/evidencias` (multipart) | Técnico asignado |
| POST | `/api/servicios/{id}/resena` | Cliente dueño |
| POST | `/api/tecnicos/me/documentos` (multipart: dni, constancia) | Técnico |
| GET | `/api/admin/tecnicos` · PATCH `/api/admin/tecnicos/{id}/verificar` · GET `/api/admin/reportes/resumen` | Admin |
| GET | `/api/archivos/{id}` | Según permisos del archivo |
| POST | `/api/dispositivos` (token FCM) | Autenticado |

