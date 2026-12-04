using ArqApp.Datos;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Comun;

public static class Guardas
{
    /// El diseño, con seguimiento, si existe y está abierto (Borrador o EnRevision).
    public static async Task<Result<Deploy>> DisenoEditableAsync(AppDbContext db, Guid deployId, CancellationToken ct)
    {
        var d = await db.Deploys.FirstOrDefaultAsync(x => x.Id == deployId, ct);
        if (d is null) return Result<Deploy>.NotFound("El diseño no existe.");
        if (d.Estado is not (EstadoDeploy.Borrador or EstadoDeploy.EnRevision))
            return Result<Deploy>.Conflict("El diseño está cerrado: reábrelo para editarlo.");
        return Result<Deploy>.Success(d);
    }
}
