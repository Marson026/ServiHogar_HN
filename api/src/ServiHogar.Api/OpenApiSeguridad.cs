using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace ServiHogar.Api;

/// <summary>
/// Agrega el esquema de seguridad "Bearer" al documento OpenAPI para que Swagger muestre el
/// boton "Authorize" y envie el header Authorization: Bearer &lt;token&gt;.
/// </summary>
internal sealed class EsquemaBearerTransformer : IOpenApiDocumentTransformer
{
    public const string Esquema = "Bearer";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken ct)
    {
        document.Info = new OpenApiInfo
        {
            Title = "ServiHogar HN - API",
            Version = "v1",
            Description = "API REST en Arquitectura Limpia para contratar servicios tecnicos a domicilio. " +
                          "Use POST /api/auth/login, copie el accessToken y presione 'Authorize'."
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[Esquema] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Access token JWT obtenido en /api/auth/login (sin la palabra Bearer)."
        };

        // Ordena las rutas para que Swagger muestre primero la autenticacion y luego el flujo del negocio.
        string[] orden = { "/api/auth", "/api/categorias", "/api/solicitudes", "/api/ofertas", "/api/servicios",
                           "/api/tecnicos", "/api/admin", "/api/archivos", "/api/dispositivos", "/health" };
        int Rango(string ruta) => Array.FindIndex(orden, p => ruta.StartsWith(p)) is var i and >= 0 ? i : orden.Length;

        var ordenadas = new OpenApiPaths();
        foreach (var (ruta, item) in document.Paths.OrderBy(p => Rango(p.Key)))
            ordenadas.Add(ruta, item);
        document.Paths = ordenadas;

        // Swagger UI agrupa por etiqueta (controlador) en el orden de document.Tags.
        string[] etiquetas = { "Auth", "Categorias", "Solicitudes", "Ofertas", "Servicios", "Tecnicos", "Admin", "Archivos", "Dispositivos", "Salud" };
        if (document.Tags is { Count: > 0 })
        {
            var ordenTags = document.Tags.OrderBy(t => Array.IndexOf(etiquetas, t.Name) is var i and >= 0 ? i : etiquetas.Length).ToList();
            document.Tags.Clear();
            foreach (var tag in ordenTags) document.Tags.Add(tag);
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// Marca con candado solo las operaciones que requieren token ([Authorize] sin [AllowAnonymous])
/// y documenta sus respuestas 401 y 403.
/// </summary>
internal sealed class SeguridadOperacionTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var requiereToken = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();
        if (!requiereToken) return Task.CompletedTask;

        operation.Security ??= new List<OpenApiSecurityRequirement>();
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(EsquemaBearerTransformer.Esquema, context.Document)] = new List<string>()
        });

        operation.Responses ??= new OpenApiResponses();
        operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Sin token o token vencido." });

        var roles = metadata.OfType<IAuthorizeData>().Select(a => a.Roles).Where(r => !string.IsNullOrEmpty(r)).Distinct().ToList();
        if (roles.Count > 0)
        {
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = "El rol no tiene permiso." });
            operation.Description = $"Roles permitidos: {string.Join(" / ", roles)}. {operation.Description}".Trim();
        }

        return Task.CompletedTask;
    }
}
