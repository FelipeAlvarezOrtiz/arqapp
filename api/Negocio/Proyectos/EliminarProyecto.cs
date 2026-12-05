using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Proyectos;

/// Borrado físico, con toda su historia. Solo de un proyecto ya dado de baja y cuyas piezas nadie más usa.
public sealed class EliminarProyecto
{
    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<Unit>> Handle(Guid proyectoId, CancellationToken ct)
        {
            var p = await db.Proyectos.FirstOrDefaultAsync(x => x.Id == proyectoId, ct);
            if (p is null) return Result<Unit>.NotFound("El proyecto no existe.");
            if (p.DadoDeBajaEn is null) return Result<Unit>.Conflict("Primero da de baja el proyecto; solo se borra uno dado de baja.");

            var deploys = db.Deploys.Where(d => d.ProyectoId == proyectoId).Select(d => d.Id);
            var piezas = db.Piezas.Where(pz => pz.ProyectoDuenoId == proyectoId).Select(pz => pz.Id);
            var usadas = await (from c in db.Componentes
                                join d in db.Deploys on c.DeployId equals d.Id
                                join pr in db.Proyectos on d.ProyectoId equals pr.Id
                                where pr.Id != proyectoId && (piezas.Contains(c.PiezaId)
                                      || db.Componentes.Any(b => b.Id == c.BaseId && deploys.Contains(b.DeployId)))
                                select pr.Nombre).Distinct().ToListAsync(ct);
            if (usadas.Count > 0)
                return Result<Unit>.Conflict($"No se puede borrar: otros proyectos usan sus piezas o derivan de sus versiones ({string.Join(", ", usadas)}). Déjalo dado de baja.");

            // Todas las FK son Restrict: se borra de las hojas hacia el proyecto, en una transacción.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Operaciones.Where(o => deploys.Contains(o.DeployId)).ExecuteDeleteAsync(ct);
            await db.Vistas.Where(v => deploys.Contains(v.DeployId)).ExecuteDeleteAsync(ct);
            await db.Relaciones.Where(r => deploys.Contains(r.DeployId)).ExecuteDeleteAsync(ct);
            var componentes = db.Componentes.Where(c => deploys.Contains(c.DeployId));
            await componentes.ExecuteUpdateAsync(s => s.SetProperty(c => c.ParentId, (Guid?)null).SetProperty(c => c.BaseId, (Guid?)null), ct);
            await componentes.ExecuteDeleteAsync(ct);
            await db.Piezas.Where(pz => pz.ProyectoDuenoId == proyectoId).ExecuteDeleteAsync(ct);
            await db.Deploys.Where(d => d.ProyectoId == proyectoId).ExecuteDeleteAsync(ct);
            await db.Proyectos.Where(x => x.Id == proyectoId).ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
