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

    /// Piezas del último DEPLOY desplegado del proyecto (sin las dadas de baja ahí), cada una en su versión vigente global y sin las retiradas.
    public async Task<IReadOnlyList<Componente>> MapaVigenteAsync(Guid proyectoId)
    {
        var ultimo = await UltimoDesplegadoAsync(proyectoId);
        if (ultimo is null) return [];
        var piezas = await db.Componentes.AsNoTracking()
            .Where(c => c.DeployId == ultimo.Id && c.EstadoCambio != EstadoCambio.Baja).Select(c => c.PiezaId).ToListAsync();
        var vigentes = await VersionesVigentesAsync();
        return piezas.Where(vigentes.ContainsKey).Select(p => vigentes[p]).ToList();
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
