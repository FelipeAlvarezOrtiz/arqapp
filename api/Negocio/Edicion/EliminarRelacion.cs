using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Edicion;

public sealed class EliminarRelacion
{
    public sealed class Handler(AppDbContext db, Acceso acceso)
    {
        public async Task<Result<Unit>> Handle(Guid id, CancellationToken ct)
        {
            var e = await db.Relaciones.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (e is null) return Result<Unit>.NotFound("La relación no existe.");
            var g = await acceso.DisenoEditableAsync(e.DeployId, ct);
            if (!g.IsSuccess) return g.Como<Unit>();

            if (e.EstadoCambio == EstadoCambio.Nuevo) db.Relaciones.Remove(e);
            else e.EstadoCambio = EstadoCambio.Baja;
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
