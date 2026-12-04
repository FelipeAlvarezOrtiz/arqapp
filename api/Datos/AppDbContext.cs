using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace ArqApp.Datos;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Proyecto> Proyectos => Set<Proyecto>();
    public DbSet<Pieza> Piezas => Set<Pieza>();
    public DbSet<Deploy> Deploys => Set<Deploy>();
    public DbSet<Componente> Componentes => Set<Componente>();
    public DbSet<Relacion> Relaciones => Set<Relacion>();
    public DbSet<Vista> Vistas => Set<Vista>();
    public DbSet<Operacion> Operaciones => Set<Operacion>();
    public DbSet<TokenMcp> TokensMcp => Set<TokenMcp>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Conventions.Remove<TableNameFromDbSetConvention>(); // tablas en singular, como el modelo
        b.Properties<Enum>().HaveConversion<string>();
        b.Properties<JsonObject>().HaveConversion<JsonObjectConverter, JsonObjectComparer>().HaveColumnType("jsonb");
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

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
        });

        b.Entity<Operacion>(e =>
        {
            e.Property(x => x.Secuencia).UseIdentityAlwaysColumn();
            e.HasOne<Deploy>().WithMany().HasForeignKey(x => x.DeployId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId);
            e.HasIndex(x => new { x.DeployId, x.UsuarioId, x.Secuencia });
        });

        b.Entity<TokenMcp>().HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId);

        // Nunca se borra en cascada: borrar historia por accidente es pérdida de datos.
        Type[] propias = [typeof(Pieza), typeof(Deploy), typeof(Componente), typeof(Relacion), typeof(Vista), typeof(Operacion), typeof(TokenMcp)];
        foreach (var fk in propias.SelectMany(t => b.Entity(t).Metadata.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
