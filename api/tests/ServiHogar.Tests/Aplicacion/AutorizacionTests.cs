using Moq;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Tests.Aplicacion;

/// <summary>
/// Pruebas de AUTORIZACION (acceso denegado a quien no tiene permiso).
/// La API traduce AccesoDenegadoException a HTTP 403 Forbidden.
/// </summary>
public class AutorizacionTests
{
    private readonly Dobles _d = new();

    private static readonly UsuarioActual Cliente = new(1, Roles.Cliente);
    private static readonly UsuarioActual OtroCliente = new(2, Roles.Cliente);
    private static readonly UsuarioActual Tecnico = new(10, Roles.Tecnico);
    private static readonly UsuarioActual OtroTecnico = new(11, Roles.Tecnico);

    private Solicitud Registrar(Solicitud s)
    {
        _d.Solicitudes.Setup(r => r.ObtenerDetalleAsync(s.Id, It.IsAny<CancellationToken>())).ReturnsAsync(s);
        return s;
    }

    private static Solicitud Solicitud(string estado = EstadosSolicitud.Pendiente, int? tecnicoId = null) => new()
    {
        Id = 100,
        ClienteId = Cliente.Id,
        Cliente = new Usuario { Id = Cliente.Id, Nombre = "Ana" },
        TecnicoId = tecnicoId,
        Tecnico = tecnicoId is null ? null : new Usuario { Id = tecnicoId.Value, Nombre = "Pedro" },
        Categoria = "Fontaneria",
        Estado = estado
    };

    [Fact]
    public async Task CrearOferta_TecnicoNoVerificado_DevuelveAccesoDenegado()
    {
        _d.Usuarios.Setup(u => u.ObtenerPorIdAsync(Tecnico.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario { Id = Tecnico.Id, Rol = Roles.Tecnico, EstadoVerificacion = EstadosVerificacion.Pendiente });
        Registrar(Solicitud());

        var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            _d.Solicitud().CrearOfertaAsync(100, new CrearOfertaDto { Precio = 300, TiempoEstimado = "02:00" }, Tecnico));

        Assert.Equal(CodigosError.TecnicoNoVerificado, ex.Codigo);
        _d.Unidad.Verify(u => u.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CrearOferta_ConRolCliente_DevuelveAccesoDenegado()
    {
        await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            _d.Solicitud().CrearOfertaAsync(100, new CrearOfertaDto { Precio = 300, TiempoEstimado = "02:00" }, Cliente));
    }

    [Fact]
    public async Task CrearOferta_TecnicoVerificado_GuardaYNotificaAlCliente()
    {
        _d.Usuarios.Setup(u => u.ObtenerPorIdAsync(Tecnico.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario { Id = Tecnico.Id, Nombre = "Pedro", Rol = Roles.Tecnico, EstadoVerificacion = EstadosVerificacion.Aprobado });
        var solicitud = Registrar(Solicitud());

        var oferta = await _d.Solicitud().CrearOfertaAsync(100, new CrearOfertaDto { Precio = 300, TiempoEstimado = "02:00" }, Tecnico);

        Assert.Equal(300m, oferta.Precio);
        Assert.Single(solicitud.Ofertas);
        _d.Unidad.Verify(u => u.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Once);
        _d.Notificador.Verify(n => n.NotificarAsync(Cliente.Id, "Nueva oferta", It.IsAny<string>(),
            It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AceptarOferta_ClienteQueNoEsDueno_DevuelveAccesoDenegado()
    {
        var solicitud = Solicitud();
        solicitud.Ofertas.Add(new Oferta { Id = 5, TecnicoId = Tecnico.Id, Precio = 300 });
        _d.Solicitudes.Setup(r => r.ObtenerPorOfertaAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(solicitud);

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _d.Solicitud().AceptarOfertaAsync(5, OtroCliente));

        Assert.Equal(EstadosSolicitud.Pendiente, solicitud.Estado);
    }

    [Fact]
    public async Task CrearSolicitud_ConRolTecnico_DevuelveAccesoDenegado()
    {
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _d.Solicitud().CrearAsync(
            new CrearSolicitudDto { Categoria = "Fontaneria", Descripcion = "x" }, Array.Empty<ArchivoEntrada>(), Tecnico));
    }

    [Fact]
    public async Task CambiarEstado_TecnicoNoAsignado_DevuelveAccesoDenegado()
    {
        Registrar(Solicitud(EstadosSolicitud.Aceptada, tecnicoId: Tecnico.Id));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            _d.Solicitud().CambiarEstadoServicioAsync(100, EstadosSolicitud.EnCamino, OtroTecnico));
    }

    [Fact]
    public async Task VerDetalle_ClienteAjeno_DevuelveAccesoDenegado()
    {
        Registrar(Solicitud());

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _d.Solicitud().ObtenerDetalleAsync(100, OtroCliente));
    }

    [Fact]
    public async Task EnviarMensaje_UsuarioAjenoAlServicio_DevuelveAccesoDenegado()
    {
        Registrar(Solicitud(EstadosSolicitud.EnProceso, tecnicoId: Tecnico.Id));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            _d.Solicitud().EnviarMensajeAsync(100, new CrearMensajeDto { Texto = "hola" }, OtroTecnico));
    }

    [Fact]
    public async Task EnviarMensaje_SinTecnicoAsignado_LanzaReglaNegocio()
    {
        Registrar(Solicitud(EstadosSolicitud.Pendiente));

        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            _d.Solicitud().EnviarMensajeAsync(100, new CrearMensajeDto { Texto = "hola" }, Cliente));
    }

    [Fact]
    public async Task SolicitudesCercanas_FiltraPorRadioYOrdenaPorDistancia()
    {
        var cerca = new Solicitud { Id = 1, Latitud = 14.0723, Longitud = -87.1921, Cliente = new Usuario() };
        var medio = new Solicitud { Id = 2, Latitud = 14.1000, Longitud = -87.2000, Cliente = new Usuario() };
        var lejos = new Solicitud { Id = 3, Latitud = 15.5050, Longitud = -88.0250, Cliente = new Usuario() }; // San Pedro Sula
        _d.Solicitudes.Setup(r => r.ListarPendientesConUbicacionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { medio, lejos, cerca });

        var pagina = await _d.Solicitud().ListarCercanasAsync(Tecnico, 14.0723, -87.1921, 10, 1, 20);

        Assert.Equal(new[] { 1, 2 }, pagina.Items.Select(s => s.Id));
        Assert.Equal(0, pagina.Items[0].DistanciaKm);
    }

    [Fact]
    public async Task VerificarTecnico_AprobarSinDocumentos_LanzaReglaNegocio()
    {
        _d.Usuarios.Setup(u => u.ObtenerPorIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Usuario { Id = 10, Rol = Roles.Tecnico, EstadoVerificacion = EstadosVerificacion.Pendiente });

        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            _d.Tecnico().VerificarAsync(10, new VerificarTecnicoDto { Estado = EstadosVerificacion.Aprobado }));
    }

    [Fact]
    public void PuedeVerArchivo_DocumentoDelTecnico_SoloDuenoYAdmin()
    {
        var dni = new Archivo { Id = 1, Tipo = TiposArchivo.DocumentoDni, PropietarioId = Tecnico.Id };

        Assert.True(ArchivoService.PuedeVer(dni, Tecnico));
        Assert.True(ArchivoService.PuedeVer(dni, new UsuarioActual(99, Roles.Admin)));
        Assert.False(ArchivoService.PuedeVer(dni, Cliente));
        Assert.False(ArchivoService.PuedeVer(dni, OtroTecnico));
    }

    [Fact]
    public void DetectarTipoImagen_TextoDisfrazadoDeJpg_EsRechazado()
    {
        using var falso = new MemoryStream("no soy una imagen"u8.ToArray());
        using var jpg = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0 });

        Assert.Null(ArchivoService.DetectarTipoImagen(falso));
        Assert.Equal("image/jpeg", ArchivoService.DetectarTipoImagen(jpg)?.ContentType);
    }
}
