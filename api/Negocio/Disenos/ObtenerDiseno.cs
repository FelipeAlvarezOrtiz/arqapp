using ArqApp.Catalogo;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Disenos;

public sealed class ObtenerDiseno
{
    public sealed class Handler(AppDbContext db, Acceso acceso, Vigencia vigencia, CatalogoTipos cat)
    {
        public async Task<Result<DisenoDetalle>> Handle(Guid deployId, CancellationToken ct)
        {
            var d = await db.Deploys.AsNoTracking().FirstOrDefaultAsync(x => x.Id == deployId, ct);
            if (d is null) return Result<DisenoDetalle>.NotFound("El diseño no existe.");

            var comps = await db.Componentes.AsNoTracking().Where(c => c.DeployId == deployId).OrderBy(c => c.Orden).ToListAsync(ct);
            var duenos = await (from pz in db.Piezas.AsNoTracking()
                                join p in db.Proyectos.AsNoTracking() on pz.ProyectoDuenoId equals p.Id
                                where db.Componentes.Any(c => c.DeployId == deployId && c.PiezaId == pz.Id)
                                select new { pz.Id, Ref = new ProyectoRef(p.Id, p.Nombre, p.DadoDeBajaEn, p.ObsolescenciaEl) }).ToDictionaryAsync(x => x.Id, x => x.Ref, ct);
            var rels = await db.Relaciones.AsNoTracking().Where(r => r.DeployId == deployId).ToListAsync(ct);
            var vistas = await db.Vistas.AsNoTracking().Where(v => v.DeployId == deployId).ToListAsync(ct);

            return Result<DisenoDetalle>.Success(new(
                new(d.Id, d.ProyectoId, d.Codigo, d.Nombre, d.Objetivo, d.Estado, d.Fecha, d.DesplegadoEn, d.Version),
                comps.Select(c => new ComponenteDto(c.Id, c.PiezaId, c.BaseId, c.ParentId, c.Tipo, c.Nombre, c.Descripcion, c.EstadoCambio,
                    c.Props, c.AsignadoA, c.Orden, c.Version, duenos[c.PiezaId])).ToList(),
                rels.Select(r => new RelacionDto(r.Id, r.OrigenId, r.DestinoId, r.Tipo, r.Orden, r.Props, r.EstadoCambio, r.Version)).ToList(),
                vistas.Select(v => new VistaDto(v.Id, v.ComponenteId, v.Layout, v.Version)).ToList(),
                await vigencia.DesactualizadoAsync(deployId),
                Pendientes.Calcular(cat, comps),
                await CambiarEstado.AsIsPorConfirmarAsync(db, d, ct),
                new(await acceso.EditaAsync(d.ProyectoId, ct), await acceso.DirigeAsync(d.ProyectoId, ct))));
        }
    }
}
