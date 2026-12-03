using Moq;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Tests.Aplicacion;

/// <summary>Perfil de usuario: datos basicos, foto, contrasena y perfil publico del tecnico.</summary>
public class PerfilServiceTests
{
    private readonly Dobles _d = new();

    private Usuario Registrar(Usuario u)
    {
        _d.Usuarios.Setup(r => r.ObtenerPorIdAsync(u.Id, It.IsAny<CancellationToken>())).ReturnsAsync(u);
        return u;
    }

    private static Usuario Cliente() => new()
    {
        Id = 5, Nombre = "Ana Lopez", Correo = "ana@correo.hn", Rol = Roles.Cliente,
        PasswordHash = "bcrypt:Clave1234", CorreoVerificado = true
    };

    private static Usuario Tecnico() => new()
    {
        Id = 9, Nombre = "Pedro Martinez", Correo = "pedro@correo.hn", Rol = Roles.Tecnico,
        EstadoVerificacion = EstadosVerificacion.Aprobado, PasswordHash = "bcrypt:Clave1234", CorreoVerificado = true,
        Telefono = "9999-0000", Direccion = "Col. Kennedy"
    };

    private static ActualizarPerfilDto Datos(string nombre = "Ana Maria Lopez") => new()
    {
        Nombre = nombre, Telefono = "+504 9876-5432", Direccion = "  Col. Palmira  ", Avatar = "a3"
    };

    // ------------------------------------------------------------------ Datos basicos

    [Fact]
    public async Task Actualizar_DatosValidos_GuardaRecortadosYDevuelvePerfil()
    {
        var u = Registrar(Cliente());

        var dto = await _d.Perfil().ActualizarAsync(u.Id, Datos());

        Assert.Equal("Ana Maria Lopez", u.Nombre);
        Assert.Equal("Col. Palmira", u.Direccion);
        Assert.Equal("a3", dto.Avatar);
        Assert.Equal("ana@correo.hn", dto.Correo); // el correo no cambia
        _d.Unidad.Verify(x => x.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("A", null, null)]           // nombre muy corto
    [InlineData("Ana", "123", null)]        // telefono con pocos digitos
    [InlineData("Ana", "9876-54x2", null)]  // telefono con letras
    [InlineData("Ana", null, "a99")]        // avatar inexistente
    public async Task Actualizar_DatosInvalidos_LanzaValidacionYNoGuarda(string nombre, string? telefono, string? avatar)
    {
        var u = Registrar(Cliente());

        await Assert.ThrowsAsync<ValidacionException>(() => _d.Perfil().ActualizarAsync(u.Id,
            new ActualizarPerfilDto { Nombre = nombre, Telefono = telefono, Avatar = avatar }));

        Assert.Equal("Ana Lopez", u.Nombre);
        _d.Unidad.Verify(x => x.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Actualizar_Cliente_IgnoraDatosProfesionales()
    {
        var u = Registrar(Cliente());
        var dto = Datos(); dto.Especialidad = "Fontaneria"; dto.SobreMi = "Soy experto"; dto.Disponible = false;

        await _d.Perfil().ActualizarAsync(u.Id, dto);

        Assert.Null(u.Especialidad);
        Assert.Null(u.SobreMi);
        Assert.True(u.Disponible);
    }

    [Fact]
    public async Task Actualizar_Tecnico_GuardaOficiosYDisponibilidad()
    {
        var u = Registrar(Tecnico());

        await _d.Perfil().ActualizarAsync(u.Id, new ActualizarPerfilDto
        {
            Nombre = "Pedro Martinez", Especialidad = "Fontaneria, Electricidad", SobreMi = "8 anos de experiencia", Disponible = false
        });

        Assert.Equal("Fontaneria, Electricidad", u.Especialidad);
        Assert.Equal("8 anos de experiencia", u.SobreMi);
        Assert.False(u.Disponible);
    }

    [Fact]
    public async Task Actualizar_CamposVacios_SeGuardanComoSinDato()
    {
        var u = Registrar(Tecnico());

        await _d.Perfil().ActualizarAsync(u.Id, new ActualizarPerfilDto { Nombre = "Pedro Martinez", Telefono = "  ", Direccion = "" });

        Assert.Null(u.Telefono);
        Assert.Null(u.Direccion);
    }

    // ------------------------------------------------------------------ Contrasena

    [Fact]
    public async Task CambiarPassword_ActualCorrecta_GuardaNuevoHash()
    {
        var u = Registrar(Cliente());

        await _d.Perfil().CambiarPasswordAsync(u.Id, new CambiarPasswordDto { PasswordActual = "Clave1234", PasswordNueva = "Nueva5678" });

        Assert.Equal("bcrypt:Nueva5678", u.PasswordHash);
    }

    [Fact]
    public async Task CambiarPassword_ActualIncorrecta_NoCambia()
    {
        var u = Registrar(Cliente());

        await Assert.ThrowsAsync<ValidacionException>(() => _d.Perfil().CambiarPasswordAsync(u.Id,
            new CambiarPasswordDto { PasswordActual = "Otra0000", PasswordNueva = "Nueva5678" }));

        Assert.Equal("bcrypt:Clave1234", u.PasswordHash);
    }

    [Theory]
    [InlineData("corta1")]      // menos de 8
    [InlineData("SoloLetras")]  // sin numeros
    [InlineData("Clave1234")]   // igual a la actual
    public async Task CambiarPassword_NuevaInvalida_LanzaValidacion(string nueva)
    {
        var u = Registrar(Cliente());

        await Assert.ThrowsAsync<ValidacionException>(() => _d.Perfil().CambiarPasswordAsync(u.Id,
            new CambiarPasswordDto { PasswordActual = "Clave1234", PasswordNueva = nueva }));
    }

    [Fact]
    public async Task CambiarPassword_CuentaSoloGoogle_PuedeCrearSinActual()
    {
        var u = Cliente(); u.PasswordHash = string.Empty;
        Registrar(u);

        await _d.Perfil().CambiarPasswordAsync(u.Id, new CambiarPasswordDto { PasswordNueva = "Nueva5678" });

        Assert.True(u.TienePassword);
    }

    // ------------------------------------------------------------------ Foto

    [Fact]
    public async Task EliminarFoto_BorraArchivoDelDiscoYDeLaBase()
    {
        var u = Registrar(Cliente()); u.FotoPerfilId = 70;
        var foto = new Archivo { Id = 70, Tipo = TiposArchivo.FotoPerfil, RutaRelativa = "perfiles/x.jpg", PropietarioId = u.Id };
        _d.Archivos.Setup(a => a.ObtenerPorIdAsync(70, It.IsAny<CancellationToken>())).ReturnsAsync(foto);

        var dto = await _d.Perfil().EliminarFotoAsync(u.Id);

        Assert.Null(dto.FotoPerfilId);
        _d.Almacenamiento.Verify(a => a.EliminarAsync("perfiles/x.jpg", It.IsAny<CancellationToken>()), Times.Once);
        _d.Archivos.Verify(a => a.Eliminar(foto), Times.Once);
    }

    [Fact]
    public async Task SubirFoto_ArchivoQueNoEsImagen_LanzaValidacion()
    {
        var u = Registrar(Cliente());
        var falso = new ArchivoEntrada("foto.jpg", "image/jpeg", 10, () => new MemoryStream("no soy imagen"u8.ToArray()));

        await Assert.ThrowsAsync<ValidacionException>(() => _d.Perfil().SubirFotoAsync(u.Id, falso));
        _d.Unidad.Verify(x => x.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void FotoDePerfil_LaVeCualquierUsuarioConSesion_PeroLosDocumentosNo()
    {
        var otro = new UsuarioActual(77, Roles.Cliente);
        var foto = new Archivo { Id = 1, Tipo = TiposArchivo.FotoPerfil, PropietarioId = 9 };
        var dni = new Archivo { Id = 2, Tipo = TiposArchivo.DocumentoDni, PropietarioId = 9 };

        Assert.True(ArchivoService.PuedeVer(foto, otro));
        Assert.False(ArchivoService.PuedeVer(dni, otro));
    }

    // ------------------------------------------------------------------ Perfil publico y resumen

    [Fact]
    public async Task PerfilTecnico_NoIncluyeDatosPrivadosYAbreviaClientes()
    {
        var t = Registrar(Tecnico());
        _d.Solicitudes.Setup(s => s.ContarFinalizadasDelTecnicoAsync(t.Id, It.IsAny<CancellationToken>())).ReturnsAsync(12);
        _d.Solicitudes.Setup(s => s.ListarResenasDeTecnicoAsync(t.Id, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ResenaTecnico> { new(5, "Muy puntual", RelojFijo.Momento.UtcDateTime, "Ana Maria Lopez") });

        var perfil = await _d.Perfil().ObtenerPerfilTecnicoAsync(t.Id);

        Assert.True(perfil.Verificado);
        Assert.Equal(12, perfil.TrabajosFinalizados);
        Assert.Equal("Ana L.", perfil.Resenas.Single().NombreCliente);
        var nombres = typeof(PerfilTecnicoDto).GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain("Correo", nombres);
        Assert.DoesNotContain("Telefono", nombres);
        Assert.DoesNotContain("Direccion", nombres);
    }

    [Fact]
    public async Task PerfilTecnico_DeUnCliente_Da404()
    {
        var c = Registrar(Cliente());
        await Assert.ThrowsAsync<NoEncontradoException>(() => _d.Perfil().ObtenerPerfilTecnicoAsync(c.Id));
    }

    [Fact]
    public async Task Resumen_SoloParaTecnicos()
    {
        await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            _d.Perfil().ObtenerResumenAsync(new UsuarioActual(5, Roles.Cliente)));
    }

    [Fact]
    public async Task Resumen_CalculaGananciasYTrabajos()
    {
        var t = Registrar(Tecnico());
        _d.Solicitudes.Setup(s => s.ContarFinalizadasDelTecnicoAsync(t.Id, It.IsAny<CancellationToken>())).ReturnsAsync(3);
        _d.Solicitudes.Setup(s => s.SumarGananciasDelTecnicoAsync(t.Id, It.IsAny<CancellationToken>())).ReturnsAsync(1050m);
        _d.Solicitudes.Setup(s => s.ListarOfertasEnPendientesDelTecnicoAsync(t.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Oferta> { new() { Id = 1 } });

        var r = await _d.Perfil().ObtenerResumenAsync(new UsuarioActual(t.Id, Roles.Tecnico));

        Assert.Equal(3, r.TrabajosFinalizados);
        Assert.Equal(1050m, r.GananciasEstimadas);
        Assert.Equal(1, r.OfertasPendientes);
    }

    [Theory]
    [InlineData(true, EstadosSolicitud.Finalizada, "Aceptada")]
    [InlineData(false, EstadosSolicitud.Pendiente, "Pendiente")]
    [InlineData(false, EstadosSolicitud.Aceptada, "NoSeleccionada")]
    [InlineData(false, EstadosSolicitud.Cancelada, "NoSeleccionada")]
    public void ResultadoDeOferta_SegunEstado(bool aceptada, string estado, string esperado)
    {
        var o = new Oferta { Aceptada = aceptada, Solicitud = new Solicitud { Estado = estado } };
        Assert.Equal(esperado, PerfilService.ResultadoDeOferta(o));
    }

    [Fact]
    public void Anonimizar_BorraLosDatosDePerfil()
    {
        var t = Tecnico(); t.SobreMi = "Hola"; t.Especialidad = "Fontaneria"; t.Avatar = "a1"; t.FotoPerfilId = 3;

        t.Anonimizar(RelojFijo.Momento.UtcDateTime);

        Assert.Null(t.Telefono); Assert.Null(t.Direccion); Assert.Null(t.SobreMi);
        Assert.Null(t.Especialidad); Assert.Null(t.Avatar); Assert.Null(t.FotoPerfilId);
        Assert.False(t.Disponible);
    }
}
