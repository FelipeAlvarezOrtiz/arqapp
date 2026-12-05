using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using ArqApp.Operaciones;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Proyectos;

/// Baja lógica (o su reverso): el proyecto y su historia se conservan.
public sealed class DarDeBaja
{
    public sealed record DarDeBajaCommand(bool Baja);

    public sealed class Handler(AppDbContext db, ContextoOperacion ctx, TimeProvider reloj)
    {
        public async Task<Result<Unit>> Handle(Guid proyectoId, DarDeBajaCommand c, CancellationToken ct)
        {
            var p = await db.Proyectos.FirstOrDefaultAsync(x => x.Id == proyectoId, ct);
            if (p is null) return Result<Unit>.NotFound("El proyecto no existe.");
            p.DadoDeBajaEn = c.Baja ? reloj.GetUtcNow() : null;
            p.DadoDeBajaPor = c.Baja ? ctx.UsuarioId : null;
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
