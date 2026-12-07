using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Edicion;

public sealed class EliminarComponente
{
    public sealed class Handler(AppDbContext db, Acceso acceso)
    {
        public async Task<Result<Unit>> Handle(Guid id, CancellationToken ct)
        {
            var e = await db.Componentes.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (e is null) return Result<Unit>.NotFound("El componente no existe.");
            var g = await acceso.DisenoEditableAsync(e.DeployId, ct);
            if (!g.IsSuccess) return g.Como<Unit>();

            await DarDeBajaAsync(db, e, ct);
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }

    /// Da de baja el componente con su subárbol: lo Nuevo se borra y lo heredado pasa a Baja. Con las relaciones que tocan
    /// el subárbol se hace lo mismo. No guarda. También lo usa el PATCH con estadoCambio = Baja.
    public static async Task DarDeBajaAsync(AppDbContext db, Componente e, CancellationToken ct)
    {
        var todos = await db.Componentes.Where(x => x.DeployId == e.DeployId).ToListAsync(ct);
        var subarbol = new List<Componente> { e };
        for (var i = 0; i < subarbol.Count; i++) subarbol.AddRange(todos.Where(x => x.ParentId == subarbol[i].Id));

        var borrar = subarbol.Where(x => x.BaseId is null && x.EstadoCambio == EstadoCambio.Nuevo).ToList();
        foreach (var x in subarbol.Except(borrar)) x.EstadoCambio = EstadoCambio.Baja;

        var ids = subarbol.Select(x => x.Id).ToList();
        var idsBorrar = borrar.Select(x => x.Id).ToList();
        foreach (var r in await db.Relaciones.Where(r => r.DeployId == e.DeployId && (ids.Contains(r.OrigenId) || ids.Contains(r.DestinoId))).ToListAsync(ct))
            if (r.EstadoCambio == EstadoCambio.Nuevo || idsBorrar.Contains(r.OrigenId) || idsBorrar.Contains(r.DestinoId)) db.Relaciones.Remove(r);
            else r.EstadoCambio = EstadoCambio.Baja;
        db.Vistas.RemoveRange(await db.Vistas.Where(v => v.DeployId == e.DeployId && v.ComponenteId != null && idsBorrar.Contains(v.ComponenteId.Value)).ToListAsync(ct));
        db.Componentes.RemoveRange(borrar);
    }
}
