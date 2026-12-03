using Moq;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Tests.Aplicacion;

/// <summary>Eliminacion de cuenta (requisito de Google Play).</summary>
public class CuentaServiceTests
{
    private readonly Dobles _d = new();

    private Usuario Registrar(Usuario u)
    {
        _d.Usuarios.Setup(r => r.ObtenerPorIdAsync(u.Id, It.IsAny<CancellationToken>())).ReturnsAsync(u);
        _d.Usuarios.Setup(r => r.ObtenerPorCorreoAsync(u.Correo, It.IsAny<CancellationToken>())).ReturnsAsync(u);
        _d.Solicitudes.Setup(r => r.ListarPendientesDelClienteAsync(u.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Solicitud>());
        _d.Solicitudes.Setup(r => r.ListarOfertasEnPendientesDelTecnicoAsync(u.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Oferta>());
        return u;
    }

    private static Usuario Cliente() => new()
    {
        Id = 5, Nombre = "Ana Lopez", Correo = "ana@correo.hn", Rol = Roles.Cliente,
        PasswordHash = "bcrypt:Clave1234", CorreoVerificado = true
    };

    [Fact]
    public async Task Eliminar_ConContrasenaCorrecta_AnonimizaYRevocaSesiones()
    {
        var u = Registrar(Cliente());

        await _d.Cuenta().EliminarAsync(u.Id, new EliminarCuentaDto { Password = "Clave1234" });

        Assert.True(u.Eliminado);
        Assert.Equal("Usuario eliminado", u.Nombre);
        Assert.EndsWith("@servihogar.invalid", u.Correo);
        Assert.Empty(u.PasswordHash);
        _d.Tokens.Verify(t => t.RevocarTodosAsync(u.Id, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        _d.Dispositivos.Verify(d => d.EliminarDeUsuarioAsync(u.Id, It.IsAny<CancellationToken>()), Times.Once);
        _d.Usuarios.Verify(r => r.EliminarProveedoresAsync(u.Id, It.IsAny<CancellationToken>()), Times.Once);
        _d.Unidad.Verify(x => x.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Eliminar_ContrasenaIncorrecta_NoBorraNada()
    {
        var u = Registrar(Cliente());

        await Assert.ThrowsAsync<ValidacionException>(() =>
            _d.Cuenta().EliminarAsync(u.Id, new EliminarCuentaDto { Password = "Otra9999" }));

        Assert.False(u.Eliminado);
        _d.Unidad.Verify(x => x.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Eliminar_CuentaSoloGoogle_NoPideContrasena()
    {
        var u = Cliente(); u.PasswordHash = string.Empty;
        Registrar(u);

        await _d.Cuenta().EliminarAsync(u.Id, new EliminarCuentaDto());

        Assert.True(u.Eliminado);
    }

    [Fact]
    public async Task Eliminar_ConServicioEnCurso_LanzaReglaNegocio()
    {
        var u = Registrar(Cliente());
        _d.Solicitudes.Setup(r => r.ContarServiciosActivosAsync(u.Id, It.IsAny<CancellationToken>())).ReturnsAsync(1);

        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            _d.Cuenta().EliminarAsync(u.Id, new EliminarCuentaDto { Password = "Clave1234" }));

        Assert.False(u.Eliminado);
    }

    [Fact]
    public async Task Eliminar_Administrador_NoSePermite()
    {
        var u = Cliente(); u.Rol = Roles.Admin;
        Registrar(u);

        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            _d.Cuenta().EliminarAsync(u.Id, new EliminarCuentaDto { Password = "Clave1234" }));
    }

    [Fact]
    public async Task Eliminar_CancelaPendientesRetiraOfertasYBorraDocumentos()
    {
        var u = Cliente(); u.Rol = Roles.Tecnico;
        var dni = new Archivo { Id = 9, Tipo = TiposArchivo.DocumentoDni, RutaRelativa = "documentos/dni.jpg", PropietarioId = u.Id };
        u.Documentos.Add(dni);
        Registrar(u);
        var pendiente = new Solicitud { Id = 1, ClienteId = u.Id, Estado = EstadosSolicitud.Pendiente };
        var oferta = new Oferta { Id = 3, TecnicoId = u.Id };
        _d.Solicitudes.Setup(r => r.ListarPendientesDelClienteAsync(u.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Solicitud> { pendiente });
        _d.Solicitudes.Setup(r => r.ListarOfertasEnPendientesDelTecnicoAsync(u.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Oferta> { oferta });

        await _d.Cuenta().EliminarAsync(u.Id, new EliminarCuentaDto { Password = "Clave1234" });

        Assert.Equal(EstadosSolicitud.Cancelada, pendiente.Estado);
        _d.Solicitudes.Verify(r => r.EliminarOferta(oferta), Times.Once);
        _d.Almacenamiento.Verify(a => a.EliminarAsync("documentos/dni.jpg", It.IsAny<CancellationToken>()), Times.Once);
        _d.Archivos.Verify(a => a.Eliminar(dni), Times.Once);
        Assert.Empty(u.Documentos);
    }

    [Fact]
    public async Task EliminarDesdeWeb_CredencialesIncorrectas_LanzaNoAutorizado()
    {
        Registrar(Cliente());

        await Assert.ThrowsAsync<NoAutorizadoException>(() =>
            _d.Cuenta().EliminarDesdeWebAsync(new EliminarCuentaWebDto { Correo = "ana@correo.hn", Password = "Mala1234" }));
    }
}
