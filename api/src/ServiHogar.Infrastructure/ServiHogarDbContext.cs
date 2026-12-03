using ServiHogar.Application;
using ServiHogar.Domain;
using Microsoft.EntityFrameworkCore;

namespace ServiHogar.Infrastructure;

/// <summary>
/// Contexto de Entity Framework Core (SQLite). Tambien implementa IUnidadDeTrabajo:
/// todos los repositorios de una misma peticion comparten esta instancia, asi que un solo
/// GuardarCambiosAsync confirma todo junto.
/// </summary>
public class ServiHogarDbContext : DbContext, IUnidadDeTrabajo
{
    public ServiHogarDbContext(DbContextOptions<ServiHogarDbContext> options) : base(options) { }

    public DbSet<Solicitud> Solicitudes => Set<Solicitud>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Oferta> Ofertas => Set<Oferta>();
    public DbSet<Resena> Resenas => Set<Resena>();
    public DbSet<Mensaje> Mensajes => Set<Mensaje>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<ProveedorExterno> ProveedoresExternos => Set<ProveedorExterno>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CodigoVerificacion> CodigosVerificacion => Set<CodigoVerificacion>();
    public DbSet<DispositivoPush> DispositivosPush => Set<DispositivoPush>();
    public DbSet<Archivo> Archivos => Set<Archivo>();
    public DbSet<HistorialEstado> HistorialEstados => Set<HistorialEstado>();

    public Task GuardarCambiosAsync(CancellationToken ct = default) => SaveChangesAsync(ct);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var usuario = modelBuilder.Entity<Usuario>();
        usuario.ToTable("Usuarios");
        usuario.HasKey(u => u.Id);
        usuario.Property(u => u.Nombre).IsRequired().HasMaxLength(100);
        usuario.Property(u => u.Correo).IsRequired().HasMaxLength(150);
        usuario.Property(u => u.Rol).IsRequired().HasMaxLength(20);
        usuario.Property(u => u.EstadoVerificacion).IsRequired().HasMaxLength(20);
        usuario.Property(u => u.MotivoRechazo).HasMaxLength(300);
        usuario.Property(u => u.Telefono).HasMaxLength(PerfilReglas.TelefonoMaximo);
        usuario.Property(u => u.Direccion).HasMaxLength(PerfilReglas.DireccionMaxima);
        usuario.Property(u => u.Especialidad).HasMaxLength(PerfilReglas.EspecialidadMaxima);
        usuario.Property(u => u.SobreMi).HasMaxLength(PerfilReglas.SobreMiMaximo);
        usuario.Property(u => u.Avatar).HasMaxLength(10);
        usuario.HasIndex(u => u.Correo).IsUnique();
        usuario.Ignore(u => u.EsTecnicoAprobado);
        usuario.Ignore(u => u.TienePassword);

        var solicitud = modelBuilder.Entity<Solicitud>();
        solicitud.ToTable("Solicitudes");
        solicitud.HasKey(s => s.Id);
        solicitud.Property(s => s.Categoria).IsRequired().HasMaxLength(50);
        solicitud.Property(s => s.Descripcion).IsRequired().HasMaxLength(500);
        solicitud.Property(s => s.NotasTecnico).HasMaxLength(500);
        solicitud.Property(s => s.Estado).IsRequired().HasMaxLength(20);
        solicitud.Property(s => s.Conformidad).HasMaxLength(20);
        solicitud.Property(s => s.ProblemaReportado).HasMaxLength(500);
        solicitud.Ignore(s => s.FechaCierre);
        solicitud.Ignore(s => s.MotivoCancelacion);
        solicitud.HasIndex(s => s.Estado);
        solicitud.HasOne(s => s.Cliente).WithMany(u => u.Solicitudes).HasForeignKey(s => s.ClienteId).OnDelete(DeleteBehavior.Restrict);
        solicitud.HasOne(s => s.Tecnico).WithMany().HasForeignKey(s => s.TecnicoId).OnDelete(DeleteBehavior.Restrict);

        var oferta = modelBuilder.Entity<Oferta>();
        oferta.ToTable("Ofertas");
        oferta.HasKey(o => o.Id);
        // SQLite no tiene tipo decimal: se guarda como TEXT para no perder precision.
        oferta.Property(o => o.Precio).HasConversion<string>();
        oferta.Property(o => o.TiempoEstimado).IsRequired().HasMaxLength(5);
        oferta.HasIndex(o => new { o.SolicitudId, o.TecnicoId }).IsUnique(); // una oferta por tecnico
        oferta.HasOne(o => o.Solicitud).WithMany(s => s.Ofertas).HasForeignKey(o => o.SolicitudId).OnDelete(DeleteBehavior.Cascade);
        oferta.HasOne(o => o.Tecnico).WithMany().HasForeignKey(o => o.TecnicoId).OnDelete(DeleteBehavior.Restrict);

        var resena = modelBuilder.Entity<Resena>();
        resena.ToTable("Resenas");
        resena.HasKey(r => r.Id);
        resena.Property(r => r.Comentario).HasMaxLength(500);
        resena.HasIndex(r => r.TecnicoId);
        resena.HasOne(r => r.Solicitud).WithOne(s => s.Resena).HasForeignKey<Resena>(r => r.SolicitudId).OnDelete(DeleteBehavior.Cascade);

        var mensaje = modelBuilder.Entity<Mensaje>();
        mensaje.ToTable("Mensajes");
        mensaje.HasKey(m => m.Id);
        mensaje.Property(m => m.Texto).IsRequired().HasMaxLength(1000);
        mensaje.HasOne(m => m.Solicitud).WithMany(s => s.Mensajes).HasForeignKey(m => m.SolicitudId).OnDelete(DeleteBehavior.Cascade);
        mensaje.HasOne(m => m.Emisor).WithMany().HasForeignKey(m => m.EmisorId).OnDelete(DeleteBehavior.Restrict);

        var categoria = modelBuilder.Entity<Categoria>();
        categoria.ToTable("Categorias");
        categoria.HasKey(c => c.Id);
        categoria.Property(c => c.Nombre).IsRequired().HasMaxLength(50);
        categoria.Property(c => c.PrecioBase).HasConversion<string>();
        categoria.HasIndex(c => c.Nombre).IsUnique();

        var proveedor = modelBuilder.Entity<ProveedorExterno>();
        proveedor.ToTable("ProveedoresExternos");
        proveedor.HasKey(p => p.Id);
        proveedor.Property(p => p.Proveedor).IsRequired().HasMaxLength(30);
        proveedor.Property(p => p.IdExterno).IsRequired().HasMaxLength(255);
        proveedor.HasIndex(p => new { p.Proveedor, p.IdExterno }).IsUnique();
        proveedor.HasOne(p => p.Usuario).WithMany(u => u.ProveedoresExternos).HasForeignKey(p => p.UsuarioId).OnDelete(DeleteBehavior.Cascade);

        var refresh = modelBuilder.Entity<RefreshToken>();
        refresh.ToTable("RefreshTokens");
        refresh.HasKey(r => r.Id);
        refresh.Property(r => r.TokenHash).IsRequired().HasMaxLength(64);
        refresh.HasIndex(r => r.TokenHash).IsUnique();
        refresh.HasOne(r => r.Usuario).WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Cascade);

        var codigo = modelBuilder.Entity<CodigoVerificacion>();
        codigo.ToTable("CodigosVerificacion");
        codigo.HasKey(c => c.Id);
        codigo.Property(c => c.Tipo).IsRequired().HasMaxLength(30);
        codigo.Property(c => c.CodigoHash).IsRequired().HasMaxLength(64);
        codigo.HasIndex(c => new { c.UsuarioId, c.Tipo });
        codigo.HasOne(c => c.Usuario).WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Cascade);

        var dispositivo = modelBuilder.Entity<DispositivoPush>();
        dispositivo.ToTable("DispositivosPush");
        dispositivo.HasKey(d => d.Id);
        dispositivo.Property(d => d.Token).IsRequired().HasMaxLength(4096);
        dispositivo.HasIndex(d => d.Token).IsUnique();
        dispositivo.HasOne(d => d.Usuario).WithMany().HasForeignKey(d => d.UsuarioId).OnDelete(DeleteBehavior.Cascade);

        var archivo = modelBuilder.Entity<Archivo>();
        archivo.ToTable("Archivos");
        archivo.HasKey(a => a.Id);
        archivo.Property(a => a.Tipo).IsRequired().HasMaxLength(30);
        archivo.Property(a => a.NombreOriginal).HasMaxLength(255);
        archivo.Property(a => a.ContentType).IsRequired().HasMaxLength(50);
        archivo.Property(a => a.RutaRelativa).IsRequired().HasMaxLength(300);
        archivo.HasOne(a => a.Propietario).WithMany(u => u.Documentos).HasForeignKey(a => a.PropietarioId).OnDelete(DeleteBehavior.Cascade);
        archivo.HasOne(a => a.Solicitud).WithMany(s => s.Archivos).HasForeignKey(a => a.SolicitudId).OnDelete(DeleteBehavior.Cascade);

        var historial = modelBuilder.Entity<HistorialEstado>();
        historial.ToTable("HistorialEstados");
        historial.HasKey(h => h.Id);
        historial.Property(h => h.Estado).IsRequired().HasMaxLength(20);
        historial.Property(h => h.Motivo).HasMaxLength(320);
        historial.HasOne(h => h.Solicitud).WithMany(s => s.Historial).HasForeignKey(h => h.SolicitudId).OnDelete(DeleteBehavior.Cascade);
    }
}
