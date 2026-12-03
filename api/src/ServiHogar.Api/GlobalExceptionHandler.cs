using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Api;

/// <summary>
/// Manejo global de excepciones. Convierte cada tipo de excepcion en una respuesta JSON
/// estandar (RFC 7807 "problem+json") con el codigo HTTP correcto. Asi ningun controlador
/// necesita try/catch y nunca se filtran detalles internos (stack trace) al cliente.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is ValidacionException validacion)
        {
            var problema = new ValidationProblemDetails(validacion.Errores.ToDictionary(e => e.Key, e => e.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Revisa los datos enviados.",
                Instance = httpContext.Request.Path
            };
            Completar(problema, httpContext, validacion.Codigo);
            await Escribir(httpContext, problema);
            return true;
        }

        var (status, titulo, codigo) = exception switch
        {
            NoAutorizadoException e => (StatusCodes.Status401Unauthorized, e.Message, e.Codigo),
            AccesoDenegadoException e => (StatusCodes.Status403Forbidden, e.Message, e.Codigo),
            NoEncontradoException e => (StatusCodes.Status404NotFound, e.Message, e.Codigo),
            ReglaNegocioException e => (StatusCodes.Status409Conflict, e.Message, "ReglaNegocio"),
            ServicioNoDisponibleException e => (StatusCodes.Status503ServiceUnavailable, e.Message, e.Codigo),
            BadHttpRequestException e => (e.StatusCode, "La peticion no es valida o es demasiado grande.", null),
            OperationCanceledException => (499, "La peticion fue cancelada.", null),
            _ => (StatusCodes.Status500InternalServerError, "Ocurrio un error interno. Intenta nuevamente mas tarde.", null)
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Error al atender {Metodo} {Ruta}. TraceId: {TraceId}",
                httpContext.Request.Method, httpContext.Request.Path, httpContext.TraceIdentifier);
        }

        var detalle = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Instance = httpContext.Request.Path
        };
        Completar(detalle, httpContext, codigo);
        await Escribir(httpContext, detalle);
        return true;
    }

    private static void Completar(ProblemDetails problema, HttpContext contexto, string? codigo)
    {
        problema.Extensions["traceId"] = contexto.TraceIdentifier;
        if (codigo is not null) problema.Extensions["codigo"] = codigo;
    }

    private static Task Escribir(HttpContext contexto, ProblemDetails problema)
    {
        contexto.Response.StatusCode = problema.Status ?? 500;
        return contexto.Response.WriteAsJsonAsync(problema, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
    }
}
