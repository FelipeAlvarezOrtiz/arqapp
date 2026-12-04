using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Coordinacion;

public sealed class ActualizarDiseno
{
    /// Por pieza en conflicto: "mia" | "desplegada".
    public sealed record ActualizarDisenoCommand(IReadOnlyDictionary<Guid, string>? Resoluciones);

    public sealed class Handler(AppDbContext db, Mezcla mezcla)
    {
        public async Task<Result<Unit>> Handle(Guid deployId, ActualizarDisenoCommand c, CancellationToken ct)
        {
            var d = await db.Deploys.AsNoTracking().FirstOrDefaultAsync(x => x.Id == deployId, ct);
            if (d is null) return Result<Unit>.NotFound("El diseño no existe.");
            if (d.Estado == EstadoDeploy.Desplegado) return Result<Unit>.Conflict("El diseño ya está desplegado: su foto no cambia.");
            var res = c.Resoluciones ?? new Dictionary<Guid, string>();
            if (res.Values.Any(x => x is not ("mia" or "desplegada"))) return Result<Unit>.Failure("Cada resolución debe ser \"mia\" o \"desplegada\".");

            // Un diseño cerrado solo se actualiza si no hay nada que decidir.
            if (d.Estado is EstadoDeploy.Aprobado or EstadoDeploy.EnImplementacion && (await mezcla.PlanAsync(deployId)).Conflictos.Count > 0)
                return Result<Unit>.Conflict("Hay conflictos: reabre el diseño para resolverlos.");

            var sinResolver = await mezcla.AplicarAsync(deployId, res);
            if (sinResolver.Count > 0) return Result<Unit>.Conflict("Hay conflictos sin resolver.", sinResolver);
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
