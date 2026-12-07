using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using ArqApp.Operaciones;
using ArqApp.Negocio.EnVivo;

namespace ArqApp.Datos;

public class AppDbContext(DbContextOptions<AppDbContext> options, ContextoOperacion ctx, TimeProvider reloj, AvisoCambios aviso)
    : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Proyecto> Proyectos => Set<Proyecto>();
    public DbSet<MiembroProyecto> Miembros => Set<MiembroProyecto>();
    public DbSet<Pieza> Piezas => Set<Pieza>();
    public DbSet<Deploy> Deploys => Set<Deploy>();
    public DbSet<Componente> Componentes => Set<Componente>();
    public DbSet<Relacion> Relaciones => Set<Relacion>();
    public DbSet<Vista> Vistas => Set<Vista>();
    public DbSet<Operacion> Operaciones => Set<Operacion>();
    public DbSet<TokenMcp> TokensMcp => Set<TokenMcp>();
    public DbSet<PaginaWiki> PaginasWiki => Set<PaginaWiki>();
    public DbSet<PaginaWikiVersion> VersionesWiki => Set<PaginaWikiVersion>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Conventions.Remove<TableNameFromDbSetConvention>(); // tablas en singular, como el modelo
        b.Properties<Enum>().HaveConversion<string>();
        b.Properties<JsonObject>().HaveConversion<JsonObjectConverter, JsonObjectComparer>().HaveColumnType("jsonb");
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Proyecto>().HasOne<Usuario>().WithMany().HasForeignKey(x => x.DadoDeBajaPor);
        b.Entity<MiembroProyecto>(e =>
        {
            // Una sola pertenencia vigente por persona y proyecto; las quitadas quedan como historia.
            e.HasIndex(x => new { x.ProyectoId, x.UsuarioId }).IsUnique().HasFilter("quitado_en IS NULL");
            e.HasIndex(x => x.UsuarioId);
            // Se va con el proyecto (el borrado físico es total); las cuentas no se borran, se bloquean.
            e.HasOne<Proyecto>().WithMany().HasForeignKey(x => x.ProyectoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CreadoPor).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.QuitadoPor).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Pieza>().HasOne<Proyecto>().WithMany().HasForeignKey(x => x.ProyectoDuenoId);

        b.Entity<Deploy>(e =>
        {
            e.HasOne<Proyecto>().WithMany().HasForeignKey(x => x.ProyectoId);
            e.HasIndex(x => x.Codigo).IsUnique();
        });

        b.Entity<Componente>(e =>
        {
            e.HasOne<Deploy>().WithMany().HasForeignKey(x => x.DeployId);
            e.HasOne<Pieza>().WithMany().HasForeignKey(x => x.PiezaId);
            e.HasOne<Componente>().WithMany().HasForeignKey(x => x.BaseId);
            e.HasOne<Componente>().WithMany().HasForeignKey(x => x.ParentId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AsignadoA);
        });

        b.Entity<Relacion>(e =>
        {
            e.HasOne<Deploy>().WithMany().HasForeignKey(x => x.DeployId);
            e.HasOne<Componente>().WithMany().HasForeignKey(x => x.OrigenId);
            e.HasOne<Componente>().WithMany().HasForeignKey(x => x.DestinoId);
        });

        b.Entity<Vista>(e =>
        {
            e.HasOne<Deploy>().WithMany().HasForeignKey(x => x.DeployId);
            e.HasOne<Componente>().WithMany().HasForeignKey(x => x.ComponenteId);
            // Una vista por nivel (la raíz es ComponenteId null): dos primeros guardados a la vez chocan aquí y el segundo reintenta.
            e.HasIndex(x => new { x.DeployId, x.ComponenteId }).IsUnique().AreNullsDistinct(false);
        });

        b.Entity<Operacion>(e =>
        {
            e.Property(x => x.Secuencia).UseIdentityAlwaysColumn();
            e.HasOne<Deploy>().WithMany().HasForeignKey(x => x.DeployId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId);
            e.HasIndex(x => new { x.DeployId, x.UsuarioId, x.Secuencia });
        });

        b.Entity<TokenMcp>().HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId);

        b.Entity<PaginaWiki>().HasIndex(x => x.Slug).IsUnique();
        b.Entity<PaginaWikiVersion>(e =>
        {
            e.HasOne<PaginaWiki>().WithMany().HasForeignKey(x => x.PaginaId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CreadoPor);
            // Dos guardados sobre la misma versión base: uno gana y el otro choca aquí (409).
            e.HasIndex(x => new { x.PaginaId, x.Numero }).IsUnique();
        });

        // Nunca se borra en cascada: borrar historia por accidente es pérdida de datos.
        Type[] propias = [typeof(Proyecto), typeof(Pieza), typeof(Deploy), typeof(Componente), typeof(Relacion), typeof(Vista), typeof(Operacion), typeof(TokenMcp), typeof(PaginaWikiVersion)];
        foreach (var fk in propias.SelectMany(t => b.Entity(t).Metadata.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RegistrarOperaciones();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RegistrarOperaciones();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// Cada mutación de componente, relación, vista o deploy queda como operación firmada, en el mismo SaveChanges.
    private void RegistrarOperaciones()
    {
        if (ctx.Suspendido) return;
        var cambios = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        var auditadas = cambios.Where(e => RegistroOperaciones.Auditadas.ContainsKey(e.Metadata.ClrType)).ToList();
        if (auditadas.Count > 0 && ctx.UsuarioId is null)
            throw new InvalidOperationException("Toda mutación del modelo debe ir firmada por un usuario.");
        if (ctx.UsuarioId is not Guid u) return;

        var ahora = reloj.GetUtcNow();
        foreach (var e in cambios.Where(e => e.State == EntityState.Added))
            RegistroOperaciones.SiExiste(e, "CreadoPor", u);

        foreach (var e in auditadas)
        {
            aviso.Marcar(RegistroOperaciones.DeployDe(e));
            if (e.State != EntityState.Deleted)
            {
                RegistroOperaciones.SiExiste(e, "ModificadoPor", u);
                RegistroOperaciones.SiExiste(e, "ModificadoEn", ahora);
            }
            Operaciones.Add(new Operacion
            {
                Id = Guid.NewGuid(),
                DeployId = RegistroOperaciones.DeployDe(e),
                UsuarioId = u,
                GrupoId = ctx.GrupoId,
                Via = ctx.Via,
                Tipo = e.State switch { EntityState.Added => TipoOperacion.Crear, EntityState.Deleted => TipoOperacion.Eliminar, _ => TipoOperacion.Modificar },
                Entidad = RegistroOperaciones.Auditadas[e.Metadata.ClrType],
                EntidadId = (Guid)e.Property("Id").CurrentValue!,
                Antes = e.State == EntityState.Added ? null : RegistroOperaciones.Foto(e, originales: true),
                Despues = e.State == EntityState.Deleted ? null : RegistroOperaciones.Foto(e, originales: false),
                CreadoEn = ahora,
            });
        }
    }
}
