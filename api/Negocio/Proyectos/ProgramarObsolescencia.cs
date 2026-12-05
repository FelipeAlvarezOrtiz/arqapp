using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Proyectos;

/// Fija (o quita, con null) el día en que se proyecta dar de baja el proyecto.
public sealed class ProgramarObsolescencia
{
    public sealed record ProgramarObsolescenciaCommand(DateOnly? Fecha);

    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<Unit>> Handle(Guid proyectoId, ProgramarObsolescenciaCommand c, CancellationToken ct)
        {
            var p = await db.Proyectos.FirstOrDefaultAsync(x => x.Id == proyectoId, ct);
            if (p is null) return Result<Unit>.NotFound("El proyecto no existe.");
            p.ObsolescenciaEl = c.Fecha;
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
