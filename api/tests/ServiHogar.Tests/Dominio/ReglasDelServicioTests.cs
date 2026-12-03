using ServiHogar.Domain;

namespace ServiHogar.Tests.Dominio;

/// <summary>
/// Reglas nuevas del ciclo del servicio: cancelar con motivo, retiro del tecnico, editar/retirar oferta,
/// foto obligatoria para finalizar, conformidad del cliente, ventana de 48 h y vencimiento a 7 dias.
/// </summary>
public class ReglasDelServicioTests
{
    private static readonly DateTime Ahora = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
    private const int ClienteId = 1;
    private const int TecnicoId = 10;
    private const int OtroTecnicoId = 11;

    private static Solicitud Pendiente() => new()
    {
        Id = 100, ClienteId = ClienteId, Categoria = "Fontaneria", Descripcion = "Fuga", Estado = EstadosSolicitud.Pendiente,
        FechaCreacion = Ahora
    };

    /// <summary>Pendiente con dos ofertas y la del tecnico principal aceptada.</summary>
    private static Solicitud Aceptada()
    {
        var s = Pendiente();
        s.AgregarOferta(TecnicoId, 300m, "02:00", Ahora).Id = 1;
        s.AgregarOferta(OtroTecnicoId, 350m, "03:00", Ahora).Id = 2;
        s.AceptarOferta(1, Ahora);
        return s;
    }

    private static Solicitud Finalizada(DateTime fin)
    {
        var s = Aceptada();
        s.Archivos.Add(new Archivo { Tipo = TiposArchivo.Evidencia });
        s.CambiarEstado(EstadosSolicitud.EnCamino, Roles.Tecnico, TecnicoId, fin);
        s.CambiarEstado(EstadosSolicitud.EnProceso, Roles.Tecnico, TecnicoId, fin);
        s.CambiarEstado(EstadosSolicitud.Finalizada, Roles.Tecnico, TecnicoId, fin);
        return s;
    }

    // ---------------- Cancelar con motivo

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no")]
    public void Cancelar_SinMotivoValido_LanzaReglaNegocio(string? motivo)
    {
        var s = Pendiente();
        Assert.Throws<ReglaNegocioException>(() => s.Cancelar(Roles.Cliente, ClienteId, motivo, Ahora));
        Assert.Equal(EstadosSolicitud.Pendiente, s.Estado);
    }

    [Fact]
    public void Cancelar_ClienteConTecnicoEnCamino_EsValidoYGuardaMotivo()
    {
        var s = Aceptada();
        s.CambiarEstado(EstadosSolicitud.EnCamino, Roles.Tecnico, TecnicoId, Ahora);

        s.Cancelar(Roles.Cliente, ClienteId, "Ya lo resolvi por mi cuenta", Ahora);

        Assert.Equal(EstadosSolicitud.Cancelada, s.Estado);
        Assert.Equal("Ya lo resolvi por mi cuenta", s.MotivoCancelacion);
    }

    [Fact]
    public void Cancelar_ClienteConTrabajoEnProceso_LanzaReglaNegocio()
    {
        var s = Aceptada();
        s.CambiarEstado(EstadosSolicitud.EnCamino, Roles.Tecnico, TecnicoId, Ahora);
        s.CambiarEstado(EstadosSolicitud.EnProceso, Roles.Tecnico, TecnicoId, Ahora);

        Assert.Throws<ReglaNegocioException>(() => s.Cancelar(Roles.Cliente, ClienteId, "Ya no lo quiero", Ahora));
    }

    [Fact]
    public void CambiarEstado_ACanceladaSinMotivo_LanzaReglaNegocio()
    {
        var s = Pendiente();
        Assert.Throws<ReglaNegocioException>(() => s.CambiarEstado(EstadosSolicitud.Cancelada, Roles.Cliente, ClienteId, Ahora));
    }

    // ---------------- Retiro del tecnico

    [Fact]
    public void RetirarTecnico_VuelveAPendienteYConservaLasOtrasOfertas()
    {
        var s = Aceptada();

        var suya = s.RetirarTecnico(TecnicoId, "Se me descompuso la moto", Ahora);

        Assert.Equal(EstadosSolicitud.Pendiente, s.Estado);
        Assert.Null(s.TecnicoId);
        Assert.Equal(TecnicoId, suya!.TecnicoId);
        Assert.Single(s.Ofertas);
        Assert.Equal(OtroTecnicoId, s.Ofertas.Single().TecnicoId);
        Assert.Contains(s.Historial, h => h.Motivo != null && h.Motivo.Contains("moto"));
    }

    [Fact]
    public void RetirarTecnico_ConTrabajoEnProceso_LanzaReglaNegocio()
    {
        var s = Aceptada();
        s.CambiarEstado(EstadosSolicitud.EnCamino, Roles.Tecnico, TecnicoId, Ahora);
        s.CambiarEstado(EstadosSolicitud.EnProceso, Roles.Tecnico, TecnicoId, Ahora);

        Assert.Throws<ReglaNegocioException>(() => s.RetirarTecnico(TecnicoId, "Tengo otra emergencia", Ahora));
    }

    [Fact]
    public void RetirarTecnico_QueNoEsElAsignado_LanzaReglaNegocio()
    {
        var s = Aceptada();
        Assert.Throws<ReglaNegocioException>(() => s.RetirarTecnico(OtroTecnicoId, "Tengo otra emergencia", Ahora));
    }

    // ---------------- Editar / retirar oferta

    [Fact]
    public void EditarOferta_Pendiente_CambiaPrecioYTiempo()
    {
        var s = Pendiente();
        s.AgregarOferta(TecnicoId, 300m, "02:00", Ahora).Id = 1;

        var o = s.EditarOferta(1, TecnicoId, 280m, "01:30", Ahora);

        Assert.Equal(280m, o.Precio);
        Assert.Equal("01:30", o.TiempoEstimado);
    }

    [Fact]
    public void EditarOferta_DeOtroTecnico_LanzaReglaNegocio()
    {
        var s = Pendiente();
        s.AgregarOferta(TecnicoId, 300m, "02:00", Ahora).Id = 1;
        Assert.Throws<ReglaNegocioException>(() => s.EditarOferta(1, OtroTecnicoId, 100m, "01:00", Ahora));
    }

    [Fact]
    public void RetirarOferta_YaAceptada_LanzaReglaNegocio()
    {
        var s = Aceptada();
        Assert.Throws<ReglaNegocioException>(() => s.RetirarOferta(1, TecnicoId));
    }

    [Fact]
    public void RetirarOferta_Pendiente_LaQuita()
    {
        var s = Pendiente();
        s.AgregarOferta(TecnicoId, 300m, "02:00", Ahora).Id = 1;
        s.RetirarOferta(1, TecnicoId);
        Assert.Empty(s.Ofertas);
    }

    // ---------------- Finalizar exige evidencia

    [Fact]
    public void Finalizar_SinFotoDelTrabajo_LanzaReglaNegocio()
    {
        var s = Aceptada();
        s.CambiarEstado(EstadosSolicitud.EnCamino, Roles.Tecnico, TecnicoId, Ahora);
        s.CambiarEstado(EstadosSolicitud.EnProceso, Roles.Tecnico, TecnicoId, Ahora);

        Assert.Throws<ReglaNegocioException>(() => s.CambiarEstado(EstadosSolicitud.Finalizada, Roles.Tecnico, TecnicoId, Ahora));
    }

    [Fact]
    public void Finalizar_ConFoto_GuardaFechaDeFinalizacion()
    {
        var s = Finalizada(Ahora);
        Assert.Equal(Ahora, s.FechaFinalizacion);
        Assert.Equal(Ahora.AddHours(48), s.FechaCierre);
    }

    // ---------------- Ventana de 48 h

    [Theory]
    [InlineData(47, true)]
    [InlineData(48, true)]
    [InlineData(49, false)]
    public void ChatYEvidencias_SoloDentroDeLas48HorasDespuesDeFinalizar(int horas, bool abierto)
    {
        var s = Finalizada(Ahora);
        var momento = Ahora.AddHours(horas);

        Assert.Equal(abierto, s.PermiteChat(momento));
        Assert.Equal(abierto, s.PermiteEvidencias(momento));
    }

    [Fact]
    public void ProblemaReportado_ExtiendeLaVentana48HorasDesdeElReporte()
    {
        var s = Finalizada(Ahora);
        s.RegistrarConformidad(false, "La tuberia sigue goteando", Ahora.AddHours(40));

        Assert.True(s.PermiteChat(Ahora.AddHours(80)));
        Assert.False(s.PermiteChat(Ahora.AddHours(89)));
    }

    [Fact]
    public void Chat_Cancelada_NoPermitido()
    {
        var s = Pendiente();
        s.Cancelar(Roles.Cliente, ClienteId, "Ya no lo necesito", Ahora);
        Assert.False(s.PermiteChat(Ahora));
    }

    // ---------------- Conformidad

    [Fact]
    public void Conformidad_Conforme_SeGuardaUnaSolaVez()
    {
        var s = Finalizada(Ahora);
        s.RegistrarConformidad(true, null, Ahora);

        Assert.Equal(Conformidades.Conforme, s.Conformidad);
        Assert.Throws<ReglaNegocioException>(() => s.RegistrarConformidad(false, "Otra cosa que fallo", Ahora));
    }

    [Fact]
    public void Conformidad_ProblemaSinDescripcion_LanzaReglaNegocio()
    {
        var s = Finalizada(Ahora);
        Assert.Throws<ReglaNegocioException>(() => s.RegistrarConformidad(false, "mal", Ahora));
    }

    [Fact]
    public void Conformidad_ServicioNoFinalizado_LanzaReglaNegocio()
    {
        var s = Aceptada();
        Assert.Throws<ReglaNegocioException>(() => s.RegistrarConformidad(true, null, Ahora));
    }

    // ---------------- Vencimiento y republicar

    [Fact]
    public void Vencer_A_Los7Dias_QuedaCanceladaYVencida()
    {
        var s = Pendiente();
        Assert.False(s.DebeVencer(Ahora.AddDays(6)));
        Assert.True(s.DebeVencer(Ahora.AddDays(7)));

        s.Vencer(Ahora.AddDays(7));

        Assert.Equal(EstadosSolicitud.Cancelada, s.Estado);
        Assert.True(s.Vencida);
        Assert.Contains("Vencio", s.MotivoCancelacion);
    }

    [Fact]
    public void Republicar_Vencida_VuelveAPendienteSinOfertasViejas()
    {
        var s = Pendiente();
        s.AgregarOferta(TecnicoId, 300m, "02:00", Ahora);
        s.Vencer(Ahora.AddDays(8));

        var viejas = s.Republicar(Ahora.AddDays(9));

        Assert.Equal(EstadosSolicitud.Pendiente, s.Estado);
        Assert.False(s.Vencida);
        Assert.Single(viejas);
        Assert.Empty(s.Ofertas);
        Assert.Equal(Ahora.AddDays(9), s.FechaCreacion);
    }

    [Fact]
    public void Republicar_CanceladaPorElCliente_LanzaReglaNegocio()
    {
        var s = Pendiente();
        s.Cancelar(Roles.Cliente, ClienteId, "Ya no lo necesito", Ahora);
        Assert.Throws<ReglaNegocioException>(() => s.Republicar(Ahora));
    }

    [Fact]
    public void Normalizar_IgnoraMayusculasYEspacios()
    {
        Assert.Equal(ServicioReglas.Normalizar("  Fuga   en el BAÑO "), ServicioReglas.Normalizar("fuga en el baño"));
    }
}
