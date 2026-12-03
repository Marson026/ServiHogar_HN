using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using ServiHogar.Api;
using ServiHogar.Application;
using ServiHogar.Infrastructure;
using ServiHogar.Infrastructure.Seguridad;

var builder = WebApplication.CreateBuilder(args);

// ============================================================================================
// 1. Capas: Infraestructura (BD, repositorios, JWT, correo, Google, Firebase, archivos)
//    y Aplicacion (casos de uso). Los secretos llegan por variables de entorno (ver .env.example).
// ============================================================================================
builder.Services.AgregarInfraestructura(builder.Configuration, builder.Environment.ContentRootPath);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(builder.Configuration.GetSection("Auth").Get<ConfiguracionAuth>() ?? new ConfiguracionAuth());

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<SolicitudService>();
builder.Services.AddScoped<CategoriaService>();
builder.Services.AddScoped<ReporteService>();
builder.Services.AddScoped<TecnicoService>();
builder.Services.AddScoped<ArchivoService>();
builder.Services.AddScoped<CuentaService>();
builder.Services.AddScoped<PerfilService>();
builder.Services.AddScoped<TareasAutomaticasService>();
builder.Services.AddHostedService<ServiHogar.Api.TareasEnSegundoPlano>(); // vencimiento y recordatorios cada 15 min

// ============================================================================================
// 2. Autenticacion JWT: valida firma, emisor, audiencia y expiracion (sin margen de tolerancia).
// ============================================================================================
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtConfiguracion>()!;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization();

// ============================================================================================
// 3. Limite de peticiones para login/registro: 10 por minuto por IP (frena fuerza bruta).
// ============================================================================================
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimit:AuthPorMinuto", 10),
            Window = TimeSpan.FromMinutes(1)
        }));
});

// ============================================================================================
// 4. Controladores, validacion automatica de DTOs (400) y errores estandar (problem+json).
// ============================================================================================
builder.Services.AddControllers(options =>
{
    options.ReturnHttpNotAcceptable = true;
}).ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Revisa los datos enviados.",
            Instance = context.HttpContext.Request.Path
        };
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        problem.Extensions["codigo"] = "DatosInvalidos";
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    };
});

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions.TryAdd("traceId", context.HttpContext.TraceIdentifier);
});

// ============================================================================================
// 5. Documentacion OpenAPI con esquema Bearer (Swagger UI en /swagger).
// ============================================================================================
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<EsquemaBearerTransformer>();
    options.AddOperationTransformer<SeguridadOperacionTransformer>();
});

var app = builder.Build();

// La API puede vivir en una subcarpeta (ej. https://proyectosuthic.lat/v2) junto a otra version.
// En IIS la subcarpeta la pone el propio IIS (aplicacion dentro del sitio). "PathBase" sirve para
// simularlo en local: PathBase=/v2.
var subcarpeta = app.Configuration["PathBase"];
if (!string.IsNullOrWhiteSpace(subcarpeta)) app.UsePathBase(subcarpeta);

app.UseExceptionHandler();

// Respuestas 401/403/404/405/429 sin cuerpo -> se completan con un JSON problem+json en espanol.
app.Use(async (context, next) =>
{
    await next(context);

    if (context.Response.StatusCode < 400 || context.Response.HasStarted ||
        context.Response.ContentLength is > 0 || context.Response.ContentType is not null)
    {
        return;
    }

    var status = context.Response.StatusCode;
    var title = status switch
    {
        401 => "No autorizado. Debes iniciar sesion o tu token vencio.",
        403 => "Prohibido. Tu rol no tiene permiso para esta accion.",
        404 => "No se encontro la direccion solicitada.",
        405 => "El metodo HTTP no esta permitido en esta direccion.",
        406 => "La API devuelve datos en formato JSON. Usa Accept: application/json.",
        415 => "Tipo de contenido no soportado. Usa application/json o multipart/form-data.",
        429 => "Demasiadas peticiones. Espera un minuto e intenta de nuevo.",
        _ => "No se pudo completar la solicitud."
    };

    var problem = new ProblemDetails { Status = status, Title = title, Instance = context.Request.Path };
    problem.Extensions["traceId"] = context.TraceIdentifier;

    await Results.Json(problem, contentType: "application/problem+json", statusCode: status).ExecuteAsync(context);
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Swagger habilitado tambien en el servidor (lo pide la rubrica). Se puede apagar con Swagger__Habilitado=false.
if (app.Configuration.GetValue("Swagger:Habilitado", true))
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        // Ruta relativa: funciona igual en la raiz del sitio o dentro de una subcarpeta (/v2).
        options.SwaggerEndpoint("../openapi/v1.json", "ServiHogar HN v1");
        options.DocumentTitle = "ServiHogar HN - API";
        options.EnablePersistAuthorization();
    });
    app.MapGet("/", (HttpContext c) => Results.Redirect($"{c.Request.PathBase}/swagger")).ExcludeFromDescription();
}

// Paginas publicas que exige Google Play: politica de privacidad y eliminacion de cuenta (carpeta wwwroot).
app.UseStaticFiles();
app.MapGet("/privacidad", (HttpContext c) => Results.Redirect($"{c.Request.PathBase}/privacidad.html")).ExcludeFromDescription();
app.MapGet("/eliminar-cuenta", (HttpContext c) => Results.Redirect($"{c.Request.PathBase}/eliminar-cuenta.html")).ExcludeFromDescription();
app.MapGet("/terminos", (HttpContext c) => Results.Redirect($"{c.Request.PathBase}/terminos.html")).ExcludeFromDescription();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { estado = "ok", fecha = DateTime.UtcNow }))
    .AllowAnonymous()
    .WithTags("Salud");

app.MapControllers();

// Aplica migraciones pendientes y carga categorias / usuarios de prueba.
await app.Services.InicializarBaseDeDatosAsync();

app.Run();

/// <summary>Permite referenciar el programa desde pruebas de integracion.</summary>
public partial class Program;
