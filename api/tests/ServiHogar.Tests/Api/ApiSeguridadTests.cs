using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using ServiHogar.Api;
using ServiHogar.Api.Controllers;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Tests.Api;

/// <summary>
/// Pruebas de la capa de Presentacion: que cada endpoint exija el rol correcto
/// y que las excepciones se conviertan en el codigo HTTP correcto.
/// </summary>
public class ApiSeguridadTests
{
    private static string? RolesDe(Type controlador, string? metodo = null)
    {
        MemberInfo miembro = metodo is null ? controlador : controlador.GetMethod(metodo)!;
        return miembro.GetCustomAttribute<AuthorizeAttribute>()?.Roles;
    }

    [Theory]
    [InlineData(typeof(AdminController), null, Roles.Admin)]
    [InlineData(typeof(OfertasController), nameof(OfertasController.Aceptar), Roles.Cliente)]
    [InlineData(typeof(OfertasController), nameof(OfertasController.Editar), Roles.Tecnico)]
    [InlineData(typeof(OfertasController), nameof(OfertasController.Retirar), Roles.Tecnico)]
    [InlineData(typeof(ServiciosController), nameof(ServiciosController.Retirarse), Roles.Tecnico)]
    [InlineData(typeof(ServiciosController), nameof(ServiciosController.Conformidad), Roles.Cliente)]
    [InlineData(typeof(SolicitudesController), nameof(SolicitudesController.Republicar), Roles.Cliente)]
    [InlineData(typeof(TecnicosController), null, Roles.Tecnico)]
    [InlineData(typeof(ServiciosController), nameof(ServiciosController.ActualizarEstado), Roles.Tecnico)]
    [InlineData(typeof(ServiciosController), nameof(ServiciosController.SubirEvidencias), Roles.Tecnico)]
    [InlineData(typeof(ServiciosController), nameof(ServiciosController.Calificar), Roles.Cliente)]
    [InlineData(typeof(SolicitudesController), nameof(SolicitudesController.CrearOferta), Roles.Tecnico)]
    [InlineData(typeof(SolicitudesController), nameof(SolicitudesController.Crear), Roles.Cliente)]
    [InlineData(typeof(CategoriasController), nameof(CategoriasController.Crear), Roles.Admin)]
    public void Endpoint_ExigeElRolCorrecto(Type controlador, string? metodo, string rolEsperado)
    {
        Assert.Equal(rolEsperado, RolesDe(controlador, metodo));
    }

    [Fact]
    public void TodosLosControladoresDeNegocio_RequierenToken()
    {
        var negocio = new[] { typeof(SolicitudesController), typeof(ServiciosController), typeof(OfertasController),
                              typeof(AdminController), typeof(TecnicosController), typeof(ArchivosController) };

        Assert.All(negocio, c => Assert.NotNull(c.GetCustomAttribute<AuthorizeAttribute>()));
    }

    [Theory]
    [MemberData(nameof(Excepciones))]
    public async Task GlobalExceptionHandler_TraduceExcepcionACodigoHttp(Exception excepcion, int esperado)
    {
        var contexto = new DefaultHttpContext();
        contexto.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);

        var manejada = await handler.TryHandleAsync(contexto, excepcion, CancellationToken.None);

        Assert.True(manejada);
        Assert.Equal(esperado, contexto.Response.StatusCode);

        contexto.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(contexto.Response.Body);
        Assert.Equal(esperado, json.RootElement.GetProperty("status").GetInt32());
        Assert.False(json.RootElement.TryGetProperty("stackTrace", out _));
    }

    public static TheoryData<Exception, int> Excepciones() => new()
    {
        { new ValidacionException("Campo", "malo"), 400 },
        { new NoAutorizadoException("x"), 401 },
        { new AccesoDenegadoException("x"), 403 },
        { new NoEncontradoException("x"), 404 },
        { new ReglaNegocioException("x"), 409 },
        { new InvalidOperationException("detalle interno"), 500 }
    };
}
