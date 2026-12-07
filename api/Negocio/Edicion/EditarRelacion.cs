using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Edicion;

public sealed class EditarRelacion
{
    public sealed record EditarRelacionCommand(uint Version, int? Orden, JsonObject? Props, EstadoCambio? EstadoCambio);

    public sealed class Handler(AppDbContext db, Acceso acceso)
    {
        public async Task<Result<Unit>> Handle(Guid id, EditarRelacionCommand c, CancellationToken ct)
        {
            var e = await db.Relaciones.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (e is null) return Result<Unit>.NotFound("La relación no existe.");
            var g = await acceso.DisenoEditableAsync(e.DeployId, ct);
            if (!g.IsSuccess) return g.Como<Unit>();

            if (c.EstadoCambio is { } est && (e.EstadoCambio == EstadoCambio.Nuevo || est == EstadoCambio.Nuevo))
                return Result<Unit>.Failure("Solo una relación heredada puede darse de baja o restaurarse.");

            db.Entry(e).Property(x => x.Version).OriginalValue = c.Version;
            if (c.Orden is { } o) e.Orden = o;
            if (c.Props is not null) e.Props = c.Props;
            if (c.EstadoCambio is { } nuevo) e.EstadoCambio = nuevo;
            else if ((c.Orden is not null || c.Props is not null) && e.EstadoCambio == EstadoCambio.Existente) e.EstadoCambio = EstadoCambio.Modificado;
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
