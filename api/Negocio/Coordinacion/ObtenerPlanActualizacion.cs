using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Coordinacion;

public sealed class ObtenerPlanActualizacion
{
    public sealed class Handler(AppDbContext db, Mezcla mezcla)
    {
        public async Task<Result<PlanActualizacion>> Handle(Guid deployId, CancellationToken ct)
        {
            if (!await db.Deploys.AnyAsync(d => d.Id == deployId, ct)) return Result<PlanActualizacion>.NotFound("El diseño no existe.");
            return Result<PlanActualizacion>.Success(await mezcla.PlanAsync(deployId));
        }
    }
}
