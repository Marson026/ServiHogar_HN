using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ServiHogar.Application;
using ServiHogar.Domain;

namespace ServiHogar.Infrastructure;

/// <summary>
/// Contrasenas de los usuarios de prueba. Se leen de configuracion (variables de entorno
/// Seed__PasswordAdmin y Seed__PasswordPruebas); si no existen, NO se crean los usuarios.
/// </summary>
public sealed class SeedConfiguracion
{
    public bool Habilitado { get; set; } = true;
    public string PasswordAdmin { get; set; } = string.Empty;
    public string PasswordPruebas { get; set; } = string.Empty;
}

/// <summary>
/// Script de datos de ejemplo (seed). Se ejecuta al iniciar la API despues de aplicar las migraciones
/// y es idempotente: si los datos ya existen no los duplica.
/// </summary>
public static class DatosIniciales
{
    public const string CorreoAdmin = "admin@servihogar.hn";
    public const string CorreoCliente = "cliente@servihogar.hn";
    public const string CorreoTecnico = "tecnico@servihogar.hn";
    public const string CorreoTecnicoPendiente = "tecnico.pendiente@servihogar.hn";

    // Categorias iniciales del enunciado (precio de la visita de diagnostico).
    private static readonly (string Nombre, decimal Precio)[] Categorias =
    {
        ("Fontaneria", 250m),
        ("Electricidad", 300m),
        ("Aire acondicionado", 450m),
        ("Carpinteria", 250m),
        ("Linea blanca", 350m)
    };

    public static async Task CargarAsync(
        ServiHogarDbContext db, IPasswordHasher hasher, SeedConfiguracion config, ILogger logger,
        CancellationToken ct = default)
    {
        if (!config.Habilitado) return;

        await CargarCategoriasAsync(db, ct);
        await CorregirDatosAntiguosAsync(db, ct);

        if (string.IsNullOrWhiteSpace(config.PasswordAdmin) || string.IsNullOrWhiteSpace(config.PasswordPruebas))
        {
            logger.LogWarning("Seed: no se crearon usuarios de prueba porque faltan Seed__PasswordAdmin / Seed__PasswordPruebas.");
            await db.SaveChangesAsync(ct);
            return;
        }

        var ahora = DateTime.UtcNow;
        await CrearUsuarioAsync(db, hasher, "Administrador ServiHogar", CorreoAdmin, config.PasswordAdmin, Roles.Admin, EstadosVerificacion.Aprobado, ahora, ct);
        var cliente = await CrearUsuarioAsync(db, hasher, "Cliente de Prueba", CorreoCliente, config.PasswordPruebas, Roles.Cliente, EstadosVerificacion.Aprobado, ahora, ct);
        await CrearUsuarioAsync(db, hasher, "Tecnico Verificado", CorreoTecnico, config.PasswordPruebas, Roles.Tecnico, EstadosVerificacion.Aprobado, ahora, ct);
        await CrearUsuarioAsync(db, hasher, "Tecnico Pendiente", CorreoTecnicoPendiente, config.PasswordPruebas, Roles.Tecnico, EstadosVerificacion.Pendiente, ahora, ct);
        await db.SaveChangesAsync(ct);

        await CrearSolicitudesDeEjemploAsync(db, cliente, ahora, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Convierte las fotos antiguas en Base64 (copiadas a FotosLegado por la migracion PreservarFotosAntiguas)
    /// en archivos en disco + registros en la tabla Archivos. Se ejecuta siempre al iniciar; si no hay
    /// fotos pendientes no hace nada. Cada foto se borra de FotosLegado solo despues de guardarse bien.
    /// </summary>
    public static async Task MigrarFotosAntiguasAsync(
        ServiHogarDbContext db, IAlmacenamientoArchivos almacenamiento, ILogger logger, CancellationToken ct = default)
    {
        var conexion = db.Database.GetDbConnection();
        if (conexion.State != System.Data.ConnectionState.Open) await conexion.OpenAsync(ct);

        await using (var existe = conexion.CreateCommand())
        {
            existe.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name='FotosLegado'";
            if (Convert.ToInt32(await existe.ExecuteScalarAsync(ct)) == 0) return;
        }

        var pendientes = new List<(long Id, int SolicitudId, string Tipo, string Base64)>();
        await using (var leer = conexion.CreateCommand())
        {
            leer.CommandText = "SELECT Id, SolicitudId, Tipo, Base64 FROM FotosLegado";
            await using var lector = await leer.ExecuteReaderAsync(ct);
            while (await lector.ReadAsync(ct))
                pendientes.Add((lector.GetInt64(0), lector.GetInt32(1), lector.GetString(2), lector.GetString(3)));
        }

        var migradas = 0;
        foreach (var foto in pendientes)
        {
            var solicitud = await db.Solicitudes.SingleOrDefaultAsync(s => s.Id == foto.SolicitudId, ct);
            byte[]? bytes = null;
            try { bytes = Convert.FromBase64String(foto.Base64.Trim()); } catch (FormatException) { }

            using var stream = bytes is null ? null : new MemoryStream(bytes);
            var tipoImagen = stream is null ? null : ArchivoService.DetectarTipoImagen(stream);

            if (solicitud is not null && bytes is not null && tipoImagen is not null)
            {
                stream!.Position = 0;
                var ruta = await almacenamiento.GuardarAsync(stream, tipoImagen.Value.Extension, "legado", ct);
                db.Archivos.Add(new Archivo
                {
                    Tipo = foto.Tipo,
                    NombreOriginal = $"{foto.Tipo.ToLowerInvariant()}-{foto.SolicitudId}{tipoImagen.Value.Extension}",
                    ContentType = tipoImagen.Value.ContentType,
                    TamanoBytes = bytes.Length,
                    RutaRelativa = ruta,
                    FechaSubida = solicitud.FechaCreacion,
                    PropietarioId = foto.Tipo == TiposArchivo.Evidencia ? solicitud.TecnicoId ?? solicitud.ClienteId : solicitud.ClienteId,
                    SolicitudId = solicitud.Id
                });
                await db.SaveChangesAsync(ct);
                migradas++;
            }
            else
            {
                logger.LogWarning("Foto antigua {Id} de la solicitud {SolicitudId} no es una imagen valida; se descarta.", foto.Id, foto.SolicitudId);
            }

            await using var borrar = conexion.CreateCommand();
            borrar.CommandText = "DELETE FROM FotosLegado WHERE Id = $id";
            var parametro = borrar.CreateParameter();
            parametro.ParameterName = "$id";
            parametro.Value = foto.Id;
            borrar.Parameters.Add(parametro);
            await borrar.ExecuteNonQueryAsync(ct);
        }

        if (pendientes.Count > 0)
            logger.LogInformation("Fotos antiguas migradas a archivos: {Migradas} de {Total}.", migradas, pendientes.Count);
    }

    private static async Task CargarCategoriasAsync(ServiHogarDbContext db, CancellationToken ct)
    {
        var existentes = await db.Categorias.Select(c => c.Nombre).ToListAsync(ct);
        foreach (var (nombre, precio) in Categorias.Where(c => !existentes.Contains(c.Nombre)))
        {
            db.Categorias.Add(new Categoria { Nombre = nombre, PrecioBase = precio, Activa = true });
        }
    }

    /// <summary>Usuarios creados antes de esta version tenian EstadoVerificacion vacio.</summary>
    private static async Task CorregirDatosAntiguosAsync(ServiHogarDbContext db, CancellationToken ct)
    {
        var sinEstado = await db.Usuarios.Where(u => u.EstadoVerificacion == "").ToListAsync(ct);
        foreach (var u in sinEstado)
        {
            u.EstadoVerificacion = u.Rol == Roles.Tecnico ? EstadosVerificacion.Pendiente : EstadosVerificacion.Aprobado;
            if (string.IsNullOrWhiteSpace(u.Nombre)) u.Nombre = u.Correo;
        }
    }

    private static async Task<Usuario> CrearUsuarioAsync(
        ServiHogarDbContext db, IPasswordHasher hasher, string nombre, string correo, string password,
        string rol, string estado, DateTime ahora, CancellationToken ct)
    {
        var existente = await db.Usuarios.SingleOrDefaultAsync(u => u.Correo == correo, ct);
        if (existente is not null) return existente;

        var usuario = new Usuario
        {
            Nombre = nombre,
            Correo = correo,
            PasswordHash = hasher.Hash(password),
            Rol = rol,
            EstadoVerificacion = estado,
            CorreoVerificado = true,
            FechaRegistro = ahora
        };
        db.Usuarios.Add(usuario);
        return usuario;
    }

    private static async Task CrearSolicitudesDeEjemploAsync(ServiHogarDbContext db, Usuario cliente, DateTime ahora, CancellationToken ct)
    {
        if (await db.Solicitudes.AnyAsync(s => s.ClienteId == cliente.Id, ct)) return;

        // Coordenadas de Tegucigalpa para probar la busqueda de solicitudes cercanas.
        var ejemplos = new[]
        {
            ("Fontaneria", "Fuga de agua debajo del lavamanos del bano principal.", 14.0723, -87.1921),
            ("Electricidad", "Los tomacorrientes de la cocina dejaron de funcionar.", 14.0818, -87.2068),
            ("Aire acondicionado", "El aire acondicionado enciende pero no enfria.", 14.0650, -87.1750)
        };

        foreach (var (categoria, descripcion, lat, lng) in ejemplos)
        {
            var solicitud = new Solicitud
            {
                Categoria = categoria,
                Descripcion = descripcion,
                Latitud = lat,
                Longitud = lng,
                FechaCreacion = ahora,
                ClienteId = cliente.Id,
                Estado = EstadosSolicitud.Pendiente
            };
            solicitud.Historial.Add(new HistorialEstado { Estado = EstadosSolicitud.Pendiente, Fecha = ahora, UsuarioId = cliente.Id });
            db.Solicitudes.Add(solicitud);
        }
    }
}
