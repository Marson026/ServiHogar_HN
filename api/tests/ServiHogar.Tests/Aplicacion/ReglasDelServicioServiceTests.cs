using Moq;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Tests.Aplicacion;

/// <summary>Casos de uso nuevos: cancelar con motivo, retirarse, ofertas, conformidad, duplicados y tareas automaticas.</summary>
public class ReglasDelServicioServiceTests
{
    private readonly Dobles _d = new();
    private static readonly DateTime Ahora = RelojFijo.Momento.UtcDateTime;

    private static readonly UsuarioActual Cliente = new(1, Roles.Cliente);
    private static readonly UsuarioActual OtroCliente = new(2, Roles.Cliente);
    private static readonly UsuarioActual Tecnico = new(10, Roles.Tecnico);
    private static readonly UsuarioActual OtroTecnico = new(11, Roles.Tecnico);

    private Solicitud Registrar(Solicitud s)
    {
        _d.Solicitudes.Setup(r => r.ObtenerDetalleAsync(s.Id, It.IsAny<CancellationToken>())).ReturnsAsync(s);
        foreach (var o in s.Ofertas)
            _d.Solicitudes.Setup(r => r.ObtenerPorOfertaAsync(o.Id, It.IsAny<CancellationToken>())).ReturnsAsync(s);
        return s;
    }

    private static Solicitud ConOfertas()
    {
        var s = new Solicitud
        {
            Id = 100, ClienteId = Cliente.Id, Cliente = new Usuario { Id = Cliente.Id, Nombre = "Ana" },
            Categoria = "Fontaneria", Descripcion = "Fuga", Estado = EstadosSolicitud.Pendiente, FechaCreacion = Ahora
        };
        s.AgregarOferta(Tecnico.Id, 300m, "02:00", Ahora).Id = 1;
        s.AgregarOferta(OtroTecnico.Id, 350m, "03:00", Ahora).Id = 2;
        return s;
    }

    private void VerificarAviso(int usuarioId, Times veces) =>
        _d.Notificador.Verify(n => n.NotificarAsync(usuarioId, It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()), veces);

    [Fact]
    public async Task Cancelar_SinMotivo_DevuelveValidacion()
    {
        Registrar(ConOfertas());
        await Assert.ThrowsAsync<ValidacionException>(() => _d.Solicitud().CancelarAsync(100, " ", Cliente));
        _d.Unidad.Verify(u => u.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Cancelar_Pendiente_AvisaALosTecnicosQueOfertaron()
    {
        Registrar(ConOfertas());

        await _d.Solicitud().CancelarAsync(100, "Ya lo arregle yo", Cliente);

        VerificarAviso(Tecnico.Id, Times.Once());
        VerificarAviso(OtroTecnico.Id, Times.Once());
    }

    [Fact]
    public async Task Retirarse_AvisaAlClienteYAlTecnicoQueSigueOfertando()
    {
        var s = Registrar(ConOfertas());
        s.AceptarOferta(1, Ahora);

        await _d.Solicitud().RetirarseAsync(100, "Se me descompuso la moto", Tecnico);

        Assert.Equal(EstadosSolicitud.Pendiente, s.Estado);
        _d.Solicitudes.Verify(r => r.EliminarOferta(It.Is<Oferta>(o => o.TecnicoId == Tecnico.Id)), Times.Once);
        VerificarAviso(Cliente.Id, Times.Once());
        VerificarAviso(OtroTecnico.Id, Times.Once());
    }

    [Fact]
    public async Task Retirarse_TecnicoNoAsignado_DevuelveAccesoDenegado()
    {
        var s = Registrar(ConOfertas());
        s.AceptarOferta(1, Ahora);
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _d.Solicitud().RetirarseAsync(100, "No puedo ir hoy", OtroTecnico));
    }

    [Fact]
    public async Task EditarOferta_DeOtroTecnico_LanzaReglaNegocio()
    {
        Registrar(ConOfertas());
        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            _d.Solicitud().EditarOfertaAsync(1, new CrearOfertaDto { Precio = 100, TiempoEstimado = "01:00" }, OtroTecnico));
    }

    [Fact]
    public async Task RetirarOferta_Propia_LaElimina()
    {
        Registrar(ConOfertas());
        await _d.Solicitud().RetirarOfertaAsync(2, OtroTecnico);
        _d.Solicitudes.Verify(r => r.EliminarOferta(It.Is<Oferta>(o => o.Id == 2)), Times.Once);
    }

    [Fact]
    public async Task Conformidad_ConProblema_AvisaAlTecnicoYALosAdministradores()
    {
        var s = Registrar(ConOfertas());
        s.AceptarOferta(1, Ahora);
        s.Archivos.Add(new Archivo { Tipo = TiposArchivo.Evidencia });
        s.CambiarEstado(EstadosSolicitud.EnCamino, Roles.Tecnico, Tecnico.Id, Ahora);
        s.CambiarEstado(EstadosSolicitud.EnProceso, Roles.Tecnico, Tecnico.Id, Ahora);
        s.CambiarEstado(EstadosSolicitud.Finalizada, Roles.Tecnico, Tecnico.Id, Ahora);
        _d.Usuarios.Setup(u => u.ListarIdsAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { 99 });

        await _d.Solicitud().RegistrarConformidadAsync(100,
            new ConformidadDto { Conforme = false, Problema = "La tuberia sigue goteando" }, Cliente);

        Assert.Equal(Conformidades.Problema, s.Conformidad);
        VerificarAviso(Tecnico.Id, Times.Once());
        VerificarAviso(99, Times.Once());
    }

    [Fact]
    public async Task Conformidad_DeOtroCliente_DevuelveAccesoDenegado()
    {
        Registrar(ConOfertas());
        await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            _d.Solicitud().RegistrarConformidadAsync(100, new ConformidadDto { Conforme = true }, OtroCliente));
    }

    [Fact]
    public async Task Crear_SolicitudPendienteDuplicada_LanzaReglaNegocio()
    {
        _d.Categorias.Setup(c => c.ExisteActivaAsync("Fontaneria", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _d.Solicitudes.Setup(r => r.ListarPendientesDelClienteAsync(Cliente.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new Solicitud { Categoria = "Fontaneria", Descripcion = "Fuga en el  baño" } });

        await Assert.ThrowsAsync<ReglaNegocioException>(() => _d.Solicitud().CrearAsync(
            new CrearSolicitudDto { Categoria = "Fontaneria", Descripcion = "fuga en el baño" }, Array.Empty<ArchivoEntrada>(), Cliente));
    }

    // ---------------- Tareas automaticas

    private TareasAutomaticasService Tareas(params Solicitud[] lista)
    {
        _d.Solicitudes.Setup(r => r.ListarParaTareasAsync(It.IsAny<CancellationToken>())).ReturnsAsync(lista);
        return new TareasAutomaticasService(_d.Solicitudes.Object, _d.Unidad.Object, _d.Notificador.Object, _d.Reloj);
    }

    [Fact]
    public async Task Tareas_VenceLasPendientesDe7DiasYRecuerdaOfertasDe24Horas()
    {
        var vieja = new Solicitud { Id = 1, ClienteId = 5, Categoria = "Pintura", Estado = EstadosSolicitud.Pendiente, FechaCreacion = Ahora.AddDays(-8) };
        var conOfertas = new Solicitud { Id = 2, ClienteId = 6, Categoria = "Fontaneria", Estado = EstadosSolicitud.Pendiente, FechaCreacion = Ahora.AddDays(-2) };
        conOfertas.Ofertas.Add(new Oferta { TecnicoId = 10, FechaCreacion = Ahora.AddHours(-30) });

        var r = await Tareas(vieja, conOfertas).EjecutarAsync();

        Assert.Equal(1, r.Vencidas);
        Assert.Equal(1, r.RecordatoriosOfertas);
        Assert.True(vieja.Vencida);
        Assert.NotNull(conOfertas.RecordatorioOfertas);
        VerificarAviso(5, Times.Once());
        VerificarAviso(6, Times.Once());
    }

    [Fact]
    public async Task Tareas_RecuerdaCalificarYPonerseEnCamino_UnaSolaVez()
    {
        var finalizada = new Solicitud { Id = 3, ClienteId = 7, TecnicoId = 10, Estado = EstadosSolicitud.Finalizada, FechaFinalizacion = Ahora.AddHours(-25) };
        var aceptada = new Solicitud { Id = 4, ClienteId = 8, TecnicoId = 12, Estado = EstadosSolicitud.Aceptada, FechaActualizacion = Ahora.AddHours(-4) };
        var tareas = Tareas(finalizada, aceptada);

        var r1 = await tareas.EjecutarAsync();
        var r2 = await tareas.EjecutarAsync();

        Assert.Equal(1, r1.RecordatoriosCalificar);
        Assert.Equal(1, r1.RecordatoriosEnCamino);
        Assert.Equal(0, r2.RecordatoriosCalificar + r2.RecordatoriosEnCamino);
        VerificarAviso(7, Times.Once());
        VerificarAviso(12, Times.Once());
    }

    [Fact]
    public async Task Tareas_SinNadaPendiente_NoGuardaNiAvisa()
    {
        var reciente = new Solicitud { Id = 5, ClienteId = 9, Estado = EstadosSolicitud.Pendiente, FechaCreacion = Ahora.AddHours(-1) };

        var r = await Tareas(reciente).EjecutarAsync();

        Assert.Equal(new TareasAutomaticasService.Resumen(0, 0, 0, 0), r);
        _d.Unidad.Verify(u => u.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
