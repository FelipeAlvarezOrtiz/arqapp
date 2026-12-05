using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using ArqApp.Negocio.Disenos;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.CatalogoGlobal;

public sealed record DeployRef(Guid Id, string? Codigo);

public sealed record PiezaCatalogo(Guid PiezaId, string Tipo, string Nombre, string? Descripcion, IReadOnlyList<string> Ruta,
    ProyectoRef ProyectoDueno, string Origen, DeployRef? Deploy);

/// Candidatas del catálogo global: versiones vigentes no retiradas y componentes nuevos de diseños abiertos.
public sealed class Candidatas(AppDbContext db, Vigencia vigencia)
{
    public async Task<List<(Componente C, string Origen)>> ListarAsync(string? tipo, CancellationToken ct)
    {
        var vigentes = (await vigencia.VersionesVigentesAsync()).Values.Where(c => tipo is null || c.Tipo == tipo)
            .Select(c => (c, "vigente"));
        var nuevos = await db.Componentes.AsNoTracking()
            .Where(c => c.EstadoCambio == EstadoCambio.Nuevo && (tipo == null || c.Tipo == tipo)
                && db.Deploys.Any(d => d.Id == c.DeployId && (d.Estado == EstadoDeploy.Borrador || d.Estado == EstadoDeploy.EnRevision)))
            .ToListAsync(ct);
        return vigentes.Concat(nuevos.Select(c => (c, "diseno"))).ToList();
    }

    /// Los componentes padre de `lista` (todos los ancestros), por id.
    public async Task<Dictionary<Guid, Componente>> AncestrosAsync(IEnumerable<Componente> lista, CancellationToken ct)
    {
        var res = new Dictionary<Guid, Componente>();
        var faltan = lista.Where(c => c.ParentId is not null).Select(c => c.ParentId!.Value).Distinct().ToList();
        while (faltan.Count > 0)
        {
            var cargados = await db.Componentes.AsNoTracking().Where(c => faltan.Contains(c.Id)).ToListAsync(ct);
            foreach (var c in cargados) res[c.Id] = c;
            faltan = cargados.Where(c => c.ParentId is not null && !res.ContainsKey(c.ParentId.Value)).Select(c => c.ParentId!.Value).Distinct().ToList();
        }
        return res;
    }

    public async Task<IReadOnlyList<PiezaCatalogo>> ArmarAsync(IReadOnlyList<(Componente C, string Origen)> lista, CancellationToken ct)
    {
        var anc = await AncestrosAsync(lista.Select(x => x.C), ct);
        var piezas = lista.Select(x => x.C.PiezaId).ToList();
        var duenos = await (from pz in db.Piezas.AsNoTracking()
                            join p in db.Proyectos.AsNoTracking() on pz.ProyectoDuenoId equals p.Id
                            where piezas.Contains(pz.Id)
                            select new { pz.Id, Ref = new ProyectoRef(p.Id, p.Nombre, p.DadoDeBajaEn, p.ObsolescenciaEl) }).ToDictionaryAsync(x => x.Id, x => x.Ref, ct);
        var deployIds = lista.Select(x => x.C.DeployId).Distinct().ToList();
        var deploys = await db.Deploys.AsNoTracking().Where(d => deployIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => new DeployRef(d.Id, d.Codigo), ct);
        return lista.Select(x =>
        {
            var ruta = new List<string>();
            for (var p = x.C.ParentId; p is not null && anc.TryGetValue(p.Value, out var a); p = a.ParentId) ruta.Insert(0, a.Nombre);
            return new PiezaCatalogo(x.C.PiezaId, x.C.Tipo, x.C.Nombre, x.C.Descripcion, ruta, duenos[x.C.PiezaId], x.Origen, deploys[x.C.DeployId]);
        }).ToList();
    }
}
