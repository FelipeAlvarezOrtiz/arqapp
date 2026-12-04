using ArqApp.Datos;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Comun;

/// La versión vigente de una pieza es la del DEPLOY desplegado más reciente, de cualquier proyecto.
public sealed class Vigencia(AppDbContext db)
{
    private IQueryable<Componente> Desplegados() =>
        db.Componentes.AsNoTracking().Where(c => db.Deploys.Any(d => d.Id == c.DeployId && d.Estado == EstadoDeploy.Desplegado));

    public Task<Componente?> VersionVigenteAsync(Guid piezaId) =>
        Desplegados().Where(c => c.PiezaId == piezaId)
            .OrderByDescending(c => db.Deploys.Where(d => d.Id == c.DeployId).Select(d => d.DesplegadoEn).First())
            .FirstOrDefaultAsync();

    public async Task<Dictionary<Guid, Componente>> VersionesVigentesAsync(bool incluirRetiradas = false)
    {
        var filas = await Desplegados()
            .Select(c => new { c, En = db.Deploys.Where(d => d.Id == c.DeployId).Select(d => d.DesplegadoEn).First() })
            .ToListAsync();
        return filas.GroupBy(x => x.c.PiezaId)
            .Select(g => g.OrderByDescending(x => x.En).First().c)
            .Where(c => incluirRetiradas || c.EstadoCambio != EstadoCambio.Baja)
            .ToDictionary(c => c.PiezaId);
    }

    public Task<Deploy?> UltimoDesplegadoAsync(Guid proyectoId) =>
        db.Deploys.AsNoTracking().Where(d => d.ProyectoId == proyectoId && d.Estado == EstadoDeploy.Desplegado)
            .OrderByDescending(d => d.DesplegadoEn).FirstOrDefaultAsync();

    /// Piezas del último DEPLOY desplegado del proyecto, sin las dadas de baja ahí.
    public async Task<List<Guid>> PiezasDelMapaAsync(Guid proyectoId)
    {
        var ultimo = await UltimoDesplegadoAsync(proyectoId);
        if (ultimo is null) return [];
        return await db.Componentes.AsNoTracking()
            .Where(c => c.DeployId == ultimo.Id && c.EstadoCambio != EstadoCambio.Baja).Select(c => c.PiezaId).ToListAsync();
    }

    /// Las piezas del mapa del proyecto, completadas (ver `CompletarAsync`): es lo que un diseño nuevo copia y lo que uno abierto debe tener.
    public async Task<IReadOnlyList<Componente>> MapaVigenteAsync(Guid proyectoId) => await CompletarAsync(await PiezasDelMapaAsync(proyectoId));

    /// Versiones vigentes de `piezas`, con los destinos directos de sus relaciones (spec §5.3: no transitivo) y la cadena de padres
    /// de todo ello. Descarta lo que no se puede ubicar: lo retirado y lo que cuelga de un padre retirado.
    public async Task<List<Componente>> CompletarAsync(IEnumerable<Guid> piezas, Dictionary<Guid, Componente>? vigentes = null)
    {
        vigentes ??= await VersionesVigentesAsync();
        var set = new Dictionary<Guid, Componente>();
        foreach (var p in piezas) if (vigentes.TryGetValue(p, out var x)) set.TryAdd(p, x);

        var origenes = set.Values.Select(x => x.Id).ToList();
        var destinos = await (from r in db.Relaciones.AsNoTracking()
                              join c in db.Componentes.AsNoTracking() on r.DestinoId equals c.Id
                              where origenes.Contains(r.OrigenId) && r.EstadoCambio != EstadoCambio.Baja
                              select c.PiezaId).ToListAsync();
        foreach (var p in destinos) if (vigentes.TryGetValue(p, out var x)) set.TryAdd(p, x);

        // Cadena de padres: el padre de una versión se resuelve a su pieza, y de ahí a la versión vigente de esa pieza.
        var piezaDe = new Dictionary<Guid, Guid>();
        for (var frontera = set.Values.ToList(); frontera.Count > 0;)
        {
            var padres = frontera.Select(x => x.ParentId).OfType<Guid>().Where(id => !piezaDe.ContainsKey(id)).Distinct().ToList();
            foreach (var x in await db.Componentes.AsNoTracking().Where(c => padres.Contains(c.Id)).Select(c => new { c.Id, c.PiezaId }).ToListAsync())
                piezaDe[x.Id] = x.PiezaId;
            frontera = [];
            foreach (var p in padres.Select(id => piezaDe[id]).Distinct())
                if (vigentes.TryGetValue(p, out var x) && set.TryAdd(p, x)) frontera.Add(x);
        }

        bool Ubicable(Componente x) => x.ParentId is not { } id || set.ContainsKey(piezaDe[id]);
        for (var malas = set.Values.Where(x => !Ubicable(x)).ToList(); malas.Count > 0; malas = set.Values.Where(x => !Ubicable(x)).ToList())
            foreach (var x in malas) set.Remove(x.PiezaId);
        return set.Values.ToList();
    }

    /// Hay una versión más nueva de alguna pieza del diseño, o una pieza del mapa que el diseño no tiene.
    public async Task<bool> DesactualizadoAsync(Guid deployId)
    {
        var proyectoId = await db.Deploys.Where(d => d.Id == deployId).Select(d => d.ProyectoId).FirstAsync();
        var propios = await db.Componentes.AsNoTracking().Where(c => c.DeployId == deployId).ToListAsync();
        var vigentes = await VersionesVigentesAsync(incluirRetiradas: true);
        if (propios.Any(c => c.BaseId is not null && vigentes.TryGetValue(c.PiezaId, out var v) && v.Id != c.BaseId && v.Id != c.Id)) return true;
        var tiene = propios.Select(c => c.PiezaId).ToHashSet();
        return (await MapaVigenteAsync(proyectoId)).Any(c => !tiene.Contains(c.PiezaId));
    }
}
