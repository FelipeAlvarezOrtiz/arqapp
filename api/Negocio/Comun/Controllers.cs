using ArqApp.Datos;

namespace ArqApp.Negocio.Comun;

public static class Controllers
{
    /// Controller de cada endpoint: cualquier relación activa entre los dos, en cualquier sentido
    /// (controller → endpoint se infiere "rest"; endpoint → controller, "usa"). Con varios, el primero por nombre.
    public static Dictionary<Guid, Componente> PorEndpoint(IEnumerable<Componente> comps, IEnumerable<Relacion> rels)
    {
        var activos = comps.Where(c => c.EstadoCambio != EstadoCambio.Baja).ToList();
        var ctrl = activos.Where(c => c.Tipo == "controller").ToDictionary(c => c.Id);
        var eps = activos.Where(c => c.Tipo == "endpoint").Select(c => c.Id).ToHashSet();
        return rels.Where(r => r.EstadoCambio != EstadoCambio.Baja)
            .SelectMany(r => new[] { (Ep: r.DestinoId, C: r.OrigenId), (Ep: r.OrigenId, C: r.DestinoId) })
            .Where(x => eps.Contains(x.Ep) && ctrl.ContainsKey(x.C))
            .GroupBy(x => x.Ep)
            .ToDictionary(g => g.Key, g => g.Select(x => ctrl[x.C]).OrderBy(c => c.Nombre, StringComparer.Ordinal).First());
    }
}
