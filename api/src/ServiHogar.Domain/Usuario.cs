namespace ServiHogar.Domain;

public class Usuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;

    /// <summary>Hash bcrypt. Vacio cuando la cuenta se creo solo con Google.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public string Rol { get; set; } = Roles.Cliente;

    /// <summary>Solo aplica a tecnicos: Pendiente, Aprobado o Rechazado.</summary>
    public string EstadoVerificacion { get; set; } = EstadosVerificacion.Aprobado;

    /// <summary>Motivo que escribe el administrador cuando rechaza a un tecnico.</summary>
    public string? MotivoRechazo { get; set; }

    /// <summary>Se vuelve true cuando el usuario ingresa el codigo enviado a su correo (o entra con Google).</summary>
    public bool CorreoVerificado { get; set; }

    public DateTime FechaRegistro { get; set; }

    // ---------------- Perfil (lo edita el propio usuario) ----------------

    /// <summary>Telefono de contacto (opcional). No se muestra en el perfil publico.</summary>
    public string? Telefono { get; set; }

    /// <summary>Direccion o colonia habitual (opcional). No se muestra en el perfil publico.</summary>
    public string? Direccion { get; set; }

    /// <summary>Tecnicos: oficios que ofrece, separados por coma (ej. "Fontaneria, Electricidad").</summary>
    public string? Especialidad { get; set; }

    /// <summary>Tecnicos: presentacion corta que ven los clientes.</summary>
    public string? SobreMi { get; set; }

    /// <summary>Avatar ilustrado elegido (a1..a8) cuando no hay foto.</summary>
    public string? Avatar { get; set; }

    /// <summary>Tecnicos: si esta disponible para recibir solicitudes cercanas.</summary>
    public bool Disponible { get; set; } = true;

    /// <summary>Id del Archivo con la foto de perfil (null si no tiene).</summary>
    public int? FotoPerfilId { get; set; }

    /// <summary>La cuenta fue eliminada por su dueno: sus datos personales se borraron (anonimizacion).</summary>
    public bool Eliminado { get; set; }
    public DateTime? FechaEliminacion { get; set; }

    public ICollection<Solicitud> Solicitudes { get; set; } = new List<Solicitud>();
    public ICollection<ProveedorExterno> ProveedoresExternos { get; set; } = new List<ProveedorExterno>();

    /// <summary>Documentos de verificacion del tecnico (DNI y constancia de oficio).</summary>
    public ICollection<Archivo> Documentos { get; set; } = new List<Archivo>();

    public bool EsTecnicoAprobado =>
        Rol == Roles.Tecnico && EstadoVerificacion == EstadosVerificacion.Aprobado;

    public bool TienePassword => !string.IsNullOrEmpty(PasswordHash);

    /// <summary>
    /// Borra los datos personales. Se conserva el registro (sin nombre ni correo reales) para no romper
    /// el historial de solicitudes, ofertas y resenas de otras personas.
    /// </summary>
    public void Anonimizar(DateTime ahora)
    {
        Nombre = "Usuario eliminado";
        Correo = $"eliminado-{Id}-{Guid.NewGuid():N}@servihogar.invalid";
        PasswordHash = string.Empty;
        CorreoVerificado = false;
        MotivoRechazo = null;
        Telefono = null;
        Direccion = null;
        Especialidad = null;
        SobreMi = null;
        Avatar = null;
        FotoPerfilId = null;
        Disponible = false;
        Eliminado = true;
        FechaEliminacion = ahora;
    }
}
