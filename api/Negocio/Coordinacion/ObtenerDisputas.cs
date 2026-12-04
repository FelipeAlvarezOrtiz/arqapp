using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Coordinacion;

public sealed class ObtenerDisputas
{
    public sealed record Disputa(Guid ComponenteId, Guid PiezaId, Guid OtroDeployId, string? OtroCodigo, string OtroNombre, string OtroProyecto, string? AsignadoA);

    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<IReadOnlyList<Disputa>>> Handle(Guid deployId, CancellationToken ct)
        {
            if (!await db.Deploys.AnyAsync(d => d.Id == deployId, ct)) return Result<IReadOnlyList<Disputa>>.NotFound("El diseño no existe.");

            var propios = await db.Componentes.AsNoTracking().Where(c => c.DeployId == deployId).ToListAsync(ct);
            var piezas = propios.Select(c => c.PiezaId).ToList();
            var tiposNuevos = propios.Where(c => c.EstadoCambio == EstadoCambio.Nuevo).Select(c => c.Tipo).Distinct().ToList();

            // Componentes tocados en otros diseños abiertos que coinciden por pieza o (los nuevos) por tipo.
            var otros = await (from c in db.Componentes.AsNoTracking()
                               join d in db.Deploys on c.DeployId equals d.Id
                               join p in db.Proyectos on d.ProyectoId equals p.Id
                               where d.Id != deployId && (d.Estado == EstadoDeploy.Borrador || d.Estado == EstadoDeploy.EnRevision)
                                     && c.EstadoCambio != EstadoCambio.Existente
                                     && (piezas.Contains(c.PiezaId) || (c.EstadoCambio == EstadoCambio.Nuevo && tiposNuevos.Contains(c.Tipo)))
                               select new { C = c, d.Codigo, DNombre = d.Nombre, Proyecto = p.Nombre }).ToListAsync(ct);

            var padres = propios.Concat(otros.Select(o => o.C)).Where(c => c.ParentId != null).Select(c => c.ParentId!.Value).Distinct().ToList();
            var piezaDe = await db.Componentes.AsNoTracking().Where(c => padres.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.PiezaId, ct);
            Guid? PiezaPadre(Componente c) => c.ParentId is { } p ? piezaDe[p] : null;

            var usuarios = otros.Where(o => o.C.AsignadoA != null).Select(o => o.C.AsignadoA!.Value).Distinct().ToList();
            var nombres = await db.Users.AsNoTracking().Where(u => usuarios.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre, ct);

            var res = new List<Disputa>();
            foreach (var c in propios)
            {
                var clave = Normalizar.Nombre(c.Tipo, c.Nombre, c.Props);
                var padre = PiezaPadre(c);
                foreach (var g in otros.GroupBy(o => o.C.DeployId))
                {
                    var o = g.FirstOrDefault(x => x.C.PiezaId == c.PiezaId)
                        ?? (c.EstadoCambio == EstadoCambio.Nuevo ? g.FirstOrDefault(x => x.C.EstadoCambio == EstadoCambio.Nuevo && x.C.Tipo == c.Tipo
                            && Normalizar.Nombre(x.C.Tipo, x.C.Nombre, x.C.Props) == clave && PiezaPadre(x.C) == padre) : null);
                    if (o is null) continue;
                    res.Add(new(c.Id, c.PiezaId, o.C.DeployId, o.Codigo, o.DNombre, o.Proyecto,
                        o.C.AsignadoA is { } a ? nombres.GetValueOrDefault(a) : null));
                }
            }
            return Result<IReadOnlyList<Disputa>>.Success(res);
        }
    }
}
