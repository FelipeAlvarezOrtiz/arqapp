using Microsoft.EntityFrameworkCore;

public class Poliza { public int Id { get; set; } }

public class EmisionContext(DbContextOptions<EmisionContext> o) : DbContext(o)
{
    public DbSet<Poliza> Polizas => Set<Poliza>();
}
