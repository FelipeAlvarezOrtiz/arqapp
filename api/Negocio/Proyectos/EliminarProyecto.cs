using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Proyectos;

/// Borrado físico en cascada, solo para el Administrador: el proyecto, sus diseños, su historia y sus piezas.
/// En otros proyectos se borra lo que usa sus piezas (con sus hijos, relaciones y vistas); lo demás queda.
public sealed class EliminarProyecto
{
    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<Unit>> Handle(Guid proyectoId, CancellationToken ct)
        {
            if (!await db.Proyectos.AnyAsync(x => x.Id == proyectoId, ct)) return Result<Unit>.NotFound("El proyecto no existe.");

            var deploys = await db.Deploys.Where(d => d.ProyectoId == proyectoId).Select(d => d.Id).ToListAsync(ct);
            var piezas = db.Piezas.Where(pz => pz.ProyectoDuenoId == proyectoId).Select(pz => pz.Id);

            // Componentes a borrar: los de sus diseños, los que usan sus piezas en otros diseños y, hacia abajo, sus hijos.
            var borrar = (await db.Componentes.Where(c => deploys.Contains(c.DeployId) || piezas.Contains(c.PiezaId)).Select(c => c.Id).ToListAsync(ct)).ToHashSet();
            for (var nivel = borrar.ToList(); nivel.Count > 0;)
            {
                nivel = await db.Componentes.Where(c => c.ParentId != null && nivel.Contains(c.ParentId.Value) && !borrar.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct);
                borrar.UnionWith(nivel);
            }

            var relaciones = db.Relaciones.Where(r => deploys.Contains(r.DeployId) || borrar.Contains(r.OrigenId) || borrar.Contains(r.DestinoId));
            var entidades = borrar.Concat(await relaciones.Select(r => r.Id).ToListAsync(ct)).ToList();

            // Todas las FK son Restrict: se borra de las hojas hacia el proyecto, en una transacción.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // En otros proyectos, la historia de lo borrado sobra: deshacerla recrearía piezas que ya no existen.
            await db.Operaciones.Where(o => deploys.Contains(o.DeployId) || entidades.Contains(o.EntidadId)).ExecuteDeleteAsync(ct);
            await db.Vistas.Where(v => deploys.Contains(v.DeployId) || (v.ComponenteId != null && borrar.Contains(v.ComponenteId.Value))).ExecuteDeleteAsync(ct);
            await relaciones.ExecuteDeleteAsync(ct);
            // Lo que sobrevive en otros proyectos y derivaba de una versión borrada queda sin base.
            await db.Componentes.Where(c => !borrar.Contains(c.Id) && c.BaseId != null && borrar.Contains(c.BaseId.Value))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.BaseId, (Guid?)null), ct);
            var componentes = db.Componentes.Where(c => borrar.Contains(c.Id));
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
