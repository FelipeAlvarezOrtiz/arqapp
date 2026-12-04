using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Coordinacion;

public sealed record FotoRelacion(Guid DestinoPieza, string Tipo, int? Orden, JsonObject Props, EstadoCambio Estado);
public sealed record FotoPieza(string Tipo, string Nombre, string? Descripcion, JsonObject Props, Guid? PadrePieza, EstadoCambio Estado, IReadOnlyList<FotoRelacion> Relaciones);
/// `Desplegada` null = la pieza fue retirada en lo desplegado.
public sealed record Conflicto(Guid PiezaId, string Tipo, string Nombre, FotoPieza Mia, FotoPieza? Desplegada);
public sealed record PlanActualizacion(int Automaticos, int Nuevas, IReadOnlyList<Conflicto> Conflictos);

/// Mezcla de tres vías por pieza: base (de la que partió el diseño), mía (el diseño) y desplegada (la versión vigente).
public sealed class Mezcla(AppDbContext db, Vigencia v, Copiador c)
{
    private enum Accion { Rebase, TomarDesplegada, Conflicto }
    private sealed record Paso(Componente M, Componente V, Accion Accion, Conflicto? Conflicto);
    private sealed record Calculo(List<Paso> Pasos, List<Componente> Nuevas, List<Relacion> RelsVigentes, Dictionary<Guid, Guid> PiezaDe);

    public async Task<PlanActualizacion> PlanAsync(Guid deployId)
    {
        var k = await CalcularAsync(deployId);
        var conflictos = k.Pasos.Where(p => p.Conflicto is not null).Select(p => p.Conflicto!).ToList();
        return new(k.Pasos.Count - conflictos.Count, k.Nuevas.Count, conflictos);
    }

    /// Aplica en el DbContext sin guardar. Si queda algún conflicto sin resolver, lo devuelve y no toca nada.
    public async Task<IReadOnlyList<Conflicto>> AplicarAsync(Guid deployId, IReadOnlyDictionary<Guid, string> resoluciones)
    {
        var k = await CalcularAsync(deployId);
        var sinResolver = k.Pasos.Where(p => p.Conflicto is not null && !resoluciones.ContainsKey(p.M.PiezaId)).Select(p => p.Conflicto!).ToList();
        if (sinResolver.Count > 0) return sinResolver;

        var comps = await db.Componentes.Where(x => x.DeployId == deployId).ToDictionaryAsync(x => x.Id);
        var rels = await db.Relaciones.Where(r => r.DeployId == deployId).ToListAsync();
        var tomar = k.Pasos.Where(p => p.Accion == Accion.TomarDesplegada
            || (p.Accion == Accion.Conflicto && resoluciones[p.M.PiezaId] == "desplegada")).ToList();

        // Retirada en lo desplegado: se borra el componente con su subárbol y las relaciones que lo tocan.
        var borrar = tomar.Where(p => p.V.EstadoCambio == EstadoCambio.Baja).SelectMany(p => Subarbol(p.M.Id, comps.Values)).Distinct().ToList();
        db.Relaciones.RemoveRange(rels.Where(r => borrar.Contains(r.OrigenId) || borrar.Contains(r.DestinoId)));
        db.Vistas.RemoveRange(await db.Vistas.Where(x => x.DeployId == deployId && x.ComponenteId != null && borrar.Contains(x.ComponenteId.Value)).ToListAsync());
        db.Componentes.RemoveRange(borrar.Select(id => comps[id]));

        foreach (var p in k.Pasos.Where(p => !borrar.Contains(p.M.Id))) comps[p.M.Id].BaseId = p.V.Id;

        var quedan = comps.Values.Where(x => !borrar.Contains(x.Id)).ToDictionary(x => x.PiezaId, x => x.Id);
        var mapa = await c.CopiarAsync(deployId, k.Nuevas, quedan);

        foreach (var p in tomar.Where(p => p.V.EstadoCambio != EstadoCambio.Baja && !borrar.Contains(p.M.Id)))
        {
            var (m, ver) = (comps[p.M.Id], p.V);
            (m.Tipo, m.Nombre, m.Descripcion, m.Props, m.EstadoCambio) = (ver.Tipo, ver.Nombre, ver.Descripcion, (JsonObject)ver.Props.DeepClone(), EstadoCambio.Existente);
            if (ver.ParentId is null) m.ParentId = null;
            else if (mapa.TryGetValue(k.PiezaDe[ver.ParentId.Value], out var padre)) m.ParentId = padre;
            db.Relaciones.RemoveRange(rels.Where(r => r.OrigenId == m.Id));
            foreach (var r in k.RelsVigentes.Where(r => r.OrigenId == ver.Id))
                if (mapa.TryGetValue(k.PiezaDe[r.DestinoId], out var destino))
                    db.Relaciones.Add(new Relacion
                    {
                        Id = Guid.NewGuid(), DeployId = deployId, OrigenId = m.Id, DestinoId = destino, Tipo = r.Tipo, Orden = r.Orden,
                        Props = (JsonObject)r.Props.DeepClone(), EstadoCambio = EstadoCambio.Existente,
                    });
        }
        return [];
    }

    /// Solo lectura: decide qué hacer con cada componente cuya base ya no es la versión vigente de su pieza.
    private async Task<Calculo> CalcularAsync(Guid deployId)
    {
        var proyectoId = await db.Deploys.Where(d => d.Id == deployId).Select(d => d.ProyectoId).FirstAsync();
        var propios = await db.Componentes.AsNoTracking().Where(x => x.DeployId == deployId).ToListAsync();
        var relsPropias = await db.Relaciones.AsNoTracking().Where(r => r.DeployId == deployId).ToListAsync();
        var vigentes = await v.VersionesVigentesAsync(incluirRetiradas: true);
        var cand = propios.Where(m => m.BaseId is { } b && vigentes.TryGetValue(m.PiezaId, out var ver) && ver.Id != b && ver.Id != m.Id)
            .Select(m => (M: m, V: vigentes[m.PiezaId])).ToList();

        // Bases y versiones vigentes viven en otros DEPLOYs; sus relaciones dadas de baja ya no existen.
        var baseIds = cand.Select(x => x.M.BaseId!.Value).ToList();
        var bases = await db.Componentes.AsNoTracking().Where(x => baseIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var origenes = baseIds.Concat(cand.Select(x => x.V.Id)).ToList();
        var relsExt = await db.Relaciones.AsNoTracking().Where(r => origenes.Contains(r.OrigenId) && r.EstadoCambio != EstadoCambio.Baja).ToListAsync();
        var ids = bases.Values.Concat(cand.Select(x => x.V)).Select(x => x.ParentId).OfType<Guid>().Concat(relsExt.Select(r => r.DestinoId)).Distinct().ToList();
        var piezaDe = await db.Componentes.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.PiezaId);
        foreach (var p in propios) piezaDe[p.Id] = p.PiezaId;

        FotoPieza Foto(Componente x, List<Relacion> rels) => new(x.Tipo, x.Nombre, x.Descripcion, x.Props,
            x.ParentId is { } p ? piezaDe[p] : null, x.EstadoCambio,
            rels.Where(r => r.OrigenId == x.Id).Select(r => new FotoRelacion(piezaDe[r.DestinoId], r.Tipo, r.Orden, r.Props, r.EstadoCambio))
                .OrderBy(r => r.DestinoPieza).ThenBy(r => r.Tipo, StringComparer.Ordinal).ThenBy(r => r.Orden).ToList());

        // Antes de borrar una pieza retirada, también cuenta como mío lo que cambié debajo de ella y los pasos míos que llegan a ella.
        bool SubarbolTocado(Guid id)
        {
            var conRaiz = Subarbol(id, propios);
            var sinRaiz = conRaiz.Skip(1).ToList();
            return propios.Any(x => sinRaiz.Contains(x.Id) && x.EstadoCambio != EstadoCambio.Existente)
                || relsPropias.Any(r => r.EstadoCambio != EstadoCambio.Existente && (sinRaiz.Contains(r.OrigenId) || conRaiz.Contains(r.DestinoId)));
        }

        var pasos = new List<Paso>();
        foreach (var (m, ver) in cand)
        {
            var b = Normalizada(Foto(bases[m.BaseId!.Value], relsExt));
            var d = ver.EstadoCambio == EstadoCambio.Baja ? null : Normalizada(Foto(ver, relsExt));
            var mf = Foto(m, relsPropias);
            var tocadoMio = !Igual(mf, b) || (d is null && SubarbolTocado(m.Id));
            var accion = Igual(d, b) ? Accion.Rebase
                : !tocadoMio ? Accion.TomarDesplegada
                : Igual(Normalizada(mf), d) ? Accion.Rebase
                : Accion.Conflicto;
            pasos.Add(new(m, ver, accion, accion == Accion.Conflicto ? new Conflicto(m.PiezaId, m.Tipo, m.Nombre, mf, d) : null));
        }

        var tiene = propios.Select(x => x.PiezaId).ToHashSet();
        var nuevas = (await v.MapaVigenteAsync(proyectoId)).Where(x => !tiene.Contains(x.PiezaId)).ToList();
        return new(pasos, nuevas, relsExt, piezaDe);
    }

    /// El componente y todos sus descendientes.
    private static List<Guid> Subarbol(Guid id, IEnumerable<Componente> todos)
    {
        var sub = new List<Guid> { id };
        for (var i = 0; i < sub.Count; i++) sub.AddRange(todos.Where(x => x.ParentId == sub[i]).Select(x => x.Id));
        return sub;
    }

    private static FotoPieza Normalizada(FotoPieza f) =>
        f with { Estado = EstadoCambio.Existente, Relaciones = f.Relaciones.Select(r => r with { Estado = EstadoCambio.Existente }).ToList() };

    private static bool Igual(FotoPieza? a, FotoPieza? b) =>
        a is null || b is null ? a is null && b is null
            : a.Tipo == b.Tipo && a.Nombre == b.Nombre && a.Descripcion == b.Descripcion && JsonNode.DeepEquals(a.Props, b.Props)
              && a.PadrePieza == b.PadrePieza && a.Estado == b.Estado && a.Relaciones.Count == b.Relaciones.Count
              && a.Relaciones.Zip(b.Relaciones).All(x => x.First.DestinoPieza == x.Second.DestinoPieza && x.First.Tipo == x.Second.Tipo
                  && x.First.Orden == x.Second.Orden && JsonNode.DeepEquals(x.First.Props, x.Second.Props) && x.First.Estado == x.Second.Estado);
}
