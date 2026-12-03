using ServiHogar.Domain;

namespace ServiHogar.Tests.Dominio;

/// <summary>
/// Pruebas de las reglas del dominio (entidad Solicitud y maquina de estados).
/// No usan base de datos ni mocks: el dominio es C# puro gracias a la Arquitectura Limpia.
/// </summary>
public class SolicitudReglasTests
{
    private static readonly DateTime Ahora = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
    private const int ClienteId = 1;
    private const int TecnicoId = 10;

    private static Solicitud SolicitudPendiente() => new()
    {
        Id = 100,
        ClienteId = ClienteId,
        Categoria = "Fontaneria",
        Descripcion = "Fuga",
        Estado = EstadosSolicitud.Pendiente
    };

    private static Solicitud SolicitudEn(string estado)
    {
        var s = SolicitudPendiente();
        s.Estado = estado;
        s.TecnicoId = TecnicoId;
        s.Archivos.Add(new Archivo { Tipo = TiposArchivo.Evidencia }); // finalizar exige una foto del trabajo
        return s;
    }

    [Fact]
    public void AgregarOferta_EnSolicitudPendiente_LaRegistra()
    {
        var solicitud = SolicitudPendiente();

        var oferta = solicitud.AgregarOferta(TecnicoId, 350m, "02:00", Ahora);

        Assert.Single(solicitud.Ofertas);
        Assert.Equal(TecnicoId, oferta.TecnicoId);
        Assert.Equal(350m, oferta.Precio);
    }

    [Fact]
    public void AgregarOferta_MismoTecnicoDosVeces_LanzaReglaNegocio()
    {
        var solicitud = SolicitudPendiente();
        solicitud.AgregarOferta(TecnicoId, 350m, "02:00", Ahora);

        var ex = Assert.Throws<ReglaNegocioException>(() => solicitud.AgregarOferta(TecnicoId, 300m, "01:00", Ahora));
        Assert.Contains("Ya enviaste", ex.Message);
    }

    [Fact]
    public void AgregarOferta_SolicitudYaAceptada_LanzaReglaNegocio()
    {
        var solicitud = SolicitudEn(EstadosSolicitud.Aceptada);

        Assert.Throws<ReglaNegocioException>(() => solicitud.AgregarOferta(99, 300m, "01:00", Ahora));
    }

    [Fact]
    public void AceptarOferta_AsignaTecnicoCambiaEstadoYGuardaHistorial()
    {
        var solicitud = SolicitudPendiente();
        var oferta = solicitud.AgregarOferta(TecnicoId, 350m, "02:00", Ahora);
        oferta.Id = 5;

        solicitud.AceptarOferta(5, Ahora);

        Assert.Equal(EstadosSolicitud.Aceptada, solicitud.Estado);
        Assert.Equal(TecnicoId, solicitud.TecnicoId);
        Assert.True(oferta.Aceptada);
        Assert.Contains(solicitud.Historial, h => h.Estado == EstadosSolicitud.Aceptada);
    }

    [Theory]
    [InlineData(EstadosSolicitud.Aceptada, EstadosSolicitud.EnCamino)]
    [InlineData(EstadosSolicitud.EnCamino, EstadosSolicitud.EnProceso)]
    [InlineData(EstadosSolicitud.EnProceso, EstadosSolicitud.Finalizada)]
    public void CambiarEstado_TecnicoAvanzaUnPaso_EsValido(string actual, string siguiente)
    {
        var solicitud = SolicitudEn(actual);

        solicitud.CambiarEstado(siguiente, Roles.Tecnico, TecnicoId, Ahora);

        Assert.Equal(siguiente, solicitud.Estado);
        Assert.Equal(Ahora, solicitud.FechaActualizacion);
    }

    [Theory]
    [InlineData(EstadosSolicitud.Aceptada, EstadosSolicitud.Finalizada)]   // se salta pasos
    [InlineData(EstadosSolicitud.EnProceso, EstadosSolicitud.EnCamino)]    // retrocede
    [InlineData(EstadosSolicitud.EnProceso, EstadosSolicitud.Cancelada)]   // el tecnico no cancela
    [InlineData(EstadosSolicitud.Finalizada, EstadosSolicitud.EnProceso)]  // estado final
    public void CambiarEstado_TransicionInvalidaDelTecnico_LanzaReglaNegocio(string actual, string nuevo)
    {
        var solicitud = SolicitudEn(actual);

        Assert.Throws<ReglaNegocioException>(() => solicitud.CambiarEstado(nuevo, Roles.Tecnico, TecnicoId, Ahora));
        Assert.Equal(actual, solicitud.Estado);
    }

    [Theory]
    [InlineData(Roles.Cliente, EstadosSolicitud.Pendiente, true)]
    [InlineData(Roles.Cliente, EstadosSolicitud.Aceptada, true)]
    [InlineData(Roles.Cliente, EstadosSolicitud.EnProceso, false)]
    [InlineData(Roles.Admin, EstadosSolicitud.EnProceso, true)]
    [InlineData(Roles.Admin, EstadosSolicitud.Finalizada, false)]
    public void PuedeCambiar_Cancelacion_SegunRolYEstado(string rol, string actual, bool esperado)
    {
        Assert.Equal(esperado, EstadosSolicitud.PuedeCambiar(actual, EstadosSolicitud.Cancelada, rol));
    }

    [Fact]
    public void Calificar_ServicioNoFinalizado_LanzaReglaNegocio()
    {
        var solicitud = SolicitudEn(EstadosSolicitud.EnProceso);

        Assert.Throws<ReglaNegocioException>(() => solicitud.Calificar(5, "Bien", Ahora));
    }

    [Fact]
    public void Calificar_DosVeces_LanzaReglaNegocio()
    {
        var solicitud = SolicitudEn(EstadosSolicitud.Finalizada);
        solicitud.Calificar(5, "Excelente", Ahora);

        Assert.Throws<ReglaNegocioException>(() => solicitud.Calificar(4, "Otra", Ahora));
        Assert.Equal(TecnicoId, solicitud.Resena!.TecnicoId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Calificar_FueraDeRango_LanzaReglaNegocio(int estrellas)
    {
        var solicitud = SolicitudEn(EstadosSolicitud.Finalizada);

        Assert.Throws<ReglaNegocioException>(() => solicitud.Calificar(estrellas, null, Ahora));
    }

    [Theory]
    [InlineData("02:30", true)]
    [InlineData("23:59", true)]
    [InlineData("24:00", false)]
    [InlineData("dos horas", false)]
    public void ValidarOferta_FormatoDeTiempo(string tiempo, bool valido)
    {
        var errores = SolicitudReglas.ValidarOferta(300m, tiempo);

        Assert.Equal(valido, !errores.ContainsKey("TiempoEstimado"));
    }

    [Fact]
    public void DistanciaKm_TegucigalpaASanPedroSula_EsAproximadamente180Km()
    {
        var km = Geo.DistanciaKm(14.0723, -87.1921, 15.5050, -88.0250);

        Assert.InRange(km, 175, 185);
    }
}
