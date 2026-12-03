using Moq;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Tests.Aplicacion;

/// <summary>Casos de uso de autenticacion probados con repositorios simulados (Moq).</summary>
public class AuthServiceTests
{
    private readonly Dobles _d = new();

    private static RegistroDto Registro(string rol = Roles.Cliente) => new()
    {
        Nombre = "Ana Lopez",
        Correo = "Ana@Correo.hn",
        Password = "Clave1234",
        Rol = rol
    };

    [Fact]
    public async Task Registrar_ComoAdmin_EsRechazadoYNoSeGuarda()
    {
        var ex = await Assert.ThrowsAsync<ValidacionException>(() => _d.Auth().RegistrarAsync(Registro(Roles.Admin)));

        Assert.True(ex.Errores.ContainsKey("Rol"));
        _d.Usuarios.Verify(u => u.Agregar(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task Registrar_CorreoDuplicado_LanzaReglaNegocio()
    {
        _d.Usuarios.Setup(u => u.ExisteCorreoAsync("ana@correo.hn", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ReglaNegocioException>(() => _d.Auth().RegistrarAsync(Registro()));
    }

    [Fact]
    public async Task Registrar_Valido_GuardaHashCorreoNoVerificadoYEnviaCodigo()
    {
        Usuario? guardado = null;
        _d.Usuarios.Setup(u => u.Agregar(It.IsAny<Usuario>())).Callback<Usuario>(u => guardado = u);

        await _d.Auth().RegistrarAsync(Registro(Roles.Tecnico));

        Assert.NotNull(guardado);
        Assert.Equal("ana@correo.hn", guardado!.Correo);               // correo normalizado
        Assert.Equal("bcrypt:Clave1234", guardado.PasswordHash);       // nunca en texto plano
        Assert.False(guardado.CorreoVerificado);
        Assert.Equal(EstadosVerificacion.Pendiente, guardado.EstadoVerificacion);
        _d.Email.Verify(e => e.EnviarAsync("ana@correo.hn", It.IsAny<string>(), It.Is<string>(c => c.Contains("123456")), It.IsAny<CancellationToken>()), Times.Once);
        _d.Tokens.Verify(t => t.AgregarCodigo(It.Is<CodigoVerificacion>(c => c.CodigoHash == "HASH:123456")), Times.Once);
    }

    [Theory]
    [InlineData("corta1")]
    [InlineData("solamenteletras")]
    [InlineData("12345678")]
    public void ValidarFortalezaPassword_Debil_DevuelveError(string password)
    {
        Assert.NotNull(AuthService.ValidarFortalezaPassword(password));
    }

    [Fact]
    public async Task Login_CorreoNoVerificado_Devuelve403ConCodigo()
    {
        _d.Usuarios.Setup(u => u.ObtenerPorCorreoAsync("ana@correo.hn", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario { Id = 1, Correo = "ana@correo.hn", PasswordHash = "bcrypt:Clave1234", CorreoVerificado = false });

        var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            _d.Auth().LoginAsync(new LoginDto { Correo = "ana@correo.hn", Password = "Clave1234" }));

        Assert.Equal(CodigosError.CorreoNoVerificado, ex.Codigo);
    }

    [Fact]
    public async Task Login_ContrasenaIncorrecta_LanzaNoAutorizado()
    {
        _d.Usuarios.Setup(u => u.ObtenerPorCorreoAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario { Id = 1, PasswordHash = "bcrypt:Clave1234", CorreoVerificado = true });

        await Assert.ThrowsAsync<NoAutorizadoException>(() =>
            _d.Auth().LoginAsync(new LoginDto { Correo = "ana@correo.hn", Password = "Otra9999" }));
    }

    [Fact]
    public async Task Login_Correcto_DevuelveAccessYRefreshTokenGuardandoSoloElHash()
    {
        _d.Usuarios.Setup(u => u.ObtenerPorCorreoAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario { Id = 1, Rol = Roles.Cliente, PasswordHash = "bcrypt:Clave1234", CorreoVerificado = true });

        var respuesta = await _d.Auth().LoginAsync(new LoginDto { Correo = "ana@correo.hn", Password = "Clave1234" });

        Assert.Equal("jwt-de-prueba", respuesta.AccessToken);
        Assert.Equal("refresh-nuevo", respuesta.RefreshToken);
        _d.Tokens.Verify(t => t.AgregarRefreshToken(It.Is<RefreshToken>(r => r.TokenHash == "HASH:refresh-nuevo")), Times.Once);
    }

    [Fact]
    public async Task Refrescar_TokenValido_RevocaElViejoYEntregaUnoNuevo()
    {
        var viejo = new RefreshToken
        {
            UsuarioId = 1,
            Usuario = new Usuario { Id = 1, Rol = Roles.Cliente },
            FechaExpiracion = RelojFijo.Momento.UtcDateTime.AddDays(1)
        };
        _d.Tokens.Setup(t => t.ObtenerRefreshTokenAsync("HASH:abc", It.IsAny<CancellationToken>())).ReturnsAsync(viejo);

        var respuesta = await _d.Auth().RefrescarAsync(new RefreshDto { RefreshToken = "abc" });

        Assert.NotNull(viejo.FechaRevocacion);
        Assert.Equal("refresh-nuevo", respuesta.RefreshToken);
    }

    [Fact]
    public async Task Refrescar_TokenYaRevocado_CierraTodasLasSesiones()
    {
        var robado = new RefreshToken
        {
            UsuarioId = 7,
            Usuario = new Usuario { Id = 7 },
            FechaExpiracion = RelojFijo.Momento.UtcDateTime.AddDays(1),
            FechaRevocacion = RelojFijo.Momento.UtcDateTime.AddHours(-1)
        };
        _d.Tokens.Setup(t => t.ObtenerRefreshTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(robado);

        await Assert.ThrowsAsync<NoAutorizadoException>(() => _d.Auth().RefrescarAsync(new RefreshDto { RefreshToken = "robado" }));

        _d.Tokens.Verify(t => t.RevocarTodosAsync(7, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task LoginConGoogle_SinConfiguracion_LanzaServicioNoDisponible()
    {
        _d.Google.SetupGet(g => g.EstaConfigurado).Returns(false);

        await Assert.ThrowsAsync<ServicioNoDisponibleException>(() =>
            _d.Auth().LoginConGoogleAsync(new GoogleLoginDto { IdToken = "x" }));
    }

    [Fact]
    public async Task LoginConGoogle_UsuarioNuevo_LoCreaVerificadoYVinculaGoogle()
    {
        Usuario? creado = null;
        _d.Google.SetupGet(g => g.EstaConfigurado).Returns(true);
        _d.Google.Setup(g => g.ValidarAsync("id-token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UsuarioGoogle("sub-123", "Pedro@Gmail.com", true, "Pedro"));
        _d.Usuarios.Setup(u => u.Agregar(It.IsAny<Usuario>())).Callback<Usuario>(u => creado = u);

        var respuesta = await _d.Auth().LoginConGoogleAsync(new GoogleLoginDto { IdToken = "id-token" });

        Assert.NotNull(creado);
        Assert.True(creado!.CorreoVerificado);
        Assert.Equal(Roles.Cliente, creado.Rol);
        Assert.Contains(creado.ProveedoresExternos, p => p.Proveedor == ProveedorExterno.Google && p.IdExterno == "sub-123");
        Assert.Equal("jwt-de-prueba", respuesta.AccessToken);
    }
}
