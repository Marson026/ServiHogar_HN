using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ServiHogar.Application;
using ServiHogar.Infrastructure.Repositorios;
using ServiHogar.Infrastructure.Seguridad;
using ServiHogar.Infrastructure.Servicios;

namespace ServiHogar.Infrastructure;

/// <summary>
/// Registro de dependencias de la capa de Infraestructura (inyeccion de dependencias).
/// Program.cs solo llama a AgregarInfraestructura(...) y no conoce las clases concretas.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AgregarInfraestructura(
        this IServiceCollection services, IConfiguration configuration, string contentRoot)
    {
        // ---------------- Base de datos (SQLite) ----------------
        var carpetaDatos = Path.Combine(contentRoot, "App_Data");
        Directory.CreateDirectory(carpetaDatos);

        var conexion = new SqliteConnectionStringBuilder(configuration.GetConnectionString("ServiHogar") ?? string.Empty)
        {
            ForeignKeys = true
        };
        if (string.IsNullOrWhiteSpace(conexion.DataSource))
            conexion.DataSource = Path.Combine(carpetaDatos, "servihogar.db");

        services.AddDbContext<ServiHogarDbContext>(o => o.UseSqlite(conexion.ToString()));
        services.AddScoped<IUnidadDeTrabajo>(sp => sp.GetRequiredService<ServiHogarDbContext>());

        // ---------------- Repositorios ----------------
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<ITokenRepository, TokenRepository>();
        services.AddScoped<IDispositivoRepository, DispositivoRepository>();
        services.AddScoped<ISolicitudRepository, SolicitudRepository>();
        services.AddScoped<ICategoriaRepository, CategoriaRepository>();
        services.AddScoped<IArchivoRepository, ArchivoRepository>();
        services.AddScoped<IReporteRepository, ReporteRepository>();

        // ---------------- Configuracion ----------------
        var jwt = configuration.GetSection("Jwt").Get<JwtConfiguracion>() ?? new JwtConfiguracion();
        if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
            throw new InvalidOperationException(
                "Falta la variable de entorno Jwt__Key (minimo 32 caracteres). Revisa el archivo .env.example.");

        var correo = configuration.GetSection("Correo").Get<CorreoConfiguracion>() ?? new CorreoConfiguracion();
        var google = configuration.GetSection("Google").Get<GoogleConfiguracion>() ?? new GoogleConfiguracion();
        var firebase = configuration.GetSection("Firebase").Get<FirebaseConfiguracion>() ?? new FirebaseConfiguracion();
        var seed = configuration.GetSection("Seed").Get<SeedConfiguracion>() ?? new SeedConfiguracion();

        services.AddSingleton(jwt);
        services.AddSingleton(correo);
        services.AddSingleton(google);
        services.AddSingleton(firebase);
        services.AddSingleton(seed);

        // ---------------- Seguridad ----------------
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // ---------------- Servicios externos (con alternativa si no estan configurados) ----------------
        if (correo.EstaConfigurado)
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, ConsolaEmailSender>();

        services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();

        if (firebase.EstaConfigurado)
            services.AddScoped<INotificador, FcmNotificador>();
        else
            services.AddSingleton<INotificador, NotificadorSoloRegistro>();

        var carpetaArchivos = configuration["Archivos:Ruta"];
        if (string.IsNullOrWhiteSpace(carpetaArchivos))
            carpetaArchivos = Path.Combine(carpetaDatos, "uploads");
        services.AddSingleton<IAlmacenamientoArchivos>(new AlmacenamientoLocal(carpetaArchivos));

        return services;
    }

    /// <summary>Aplica las migraciones pendientes y carga los datos iniciales.</summary>
    public static async Task InicializarBaseDeDatosAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ServiHogarDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("ServiHogar.Seed");

        await db.Database.MigrateAsync(ct);
        await DatosIniciales.MigrarFotosAntiguasAsync(
            db, scope.ServiceProvider.GetRequiredService<IAlmacenamientoArchivos>(), logger, ct);
        await DatosIniciales.CargarAsync(
            db,
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
            scope.ServiceProvider.GetRequiredService<SeedConfiguracion>(),
            logger,
            ct);

        var correo = scope.ServiceProvider.GetRequiredService<CorreoConfiguracion>();
        if (!correo.EstaConfigurado)
            logger.LogWarning("SMTP no configurado: los codigos de verificacion se escribiran en el log (solo para pruebas).");
    }
}
