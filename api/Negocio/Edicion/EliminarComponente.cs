using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Edicion;

public sealed class EliminarComponente
{
    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<Unit>> Handle(Guid id, CancellationToken ct)
        {
            var e = await db.Componentes.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (e is null) return Result<Unit>.NotFound("El componente no existe.");
            var g = await Guardas.DisenoEditableAsync(db, e.DeployId, ct);
            if (!g.IsSuccess) return g.Como<Unit>();

            // Subárbol (el propio componente incluido), en memoria sobre los componentes del diseño.
            var todos = await db.Componentes.Where(x => x.DeployId == e.DeployId).ToListAsync(ct);
            var subarbol = new List<Componente> { e };
            for (var i = 0; i < subarbol.Count; i++) subarbol.AddRange(todos.Where(x => x.ParentId == subarbol[i].Id));

            var borrar = subarbol.Where(x => x.BaseId is null && x.EstadoCambio == EstadoCambio.Nuevo).ToList();
            foreach (var x in subarbol.Except(borrar)) x.EstadoCambio = EstadoCambio.Baja;

            var ids = borrar.Select(x => x.Id).ToList();
            db.Relaciones.RemoveRange(await db.Relaciones.Where(r => r.DeployId == e.DeployId && (ids.Contains(r.OrigenId) || ids.Contains(r.DestinoId))).ToListAsync(ct));
            db.Vistas.RemoveRange(await db.Vistas.Where(v => v.DeployId == e.DeployId && v.ComponenteId != null && ids.Contains(v.ComponenteId.Value)).ToListAsync(ct));
            db.Componentes.RemoveRange(borrar);
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
