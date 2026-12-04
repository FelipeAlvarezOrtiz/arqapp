using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Impacto;

public sealed class ObtenerDependientes
{
    public sealed record Dependiente(Guid PiezaId, string Nombre, string Tipo, string Proyecto, int Nivel, IReadOnlyList<string> Tipos);

    public sealed class Handler(AppDbContext db, Vigencia vigencia)
    {
        public async Task<Result<IReadOnlyList<Dependiente>>> Handle(Guid piezaId, bool transitivo, Guid? deployId, CancellationToken ct)
        {
            if (!await db.Componentes.AnyAsync(c => c.PiezaId == piezaId, ct)) return Result<IReadOnlyList<Dependiente>>.NotFound("La pieza no existe.");

            // Grafo: componentes por id, la representante de cada pieza y las relaciones activas.
            Dictionary<Guid, Componente> comps;
            Dictionary<Guid, Componente> repr;
            List<Relacion> rels;
            if (deployId is { } did)
            {
                if (!await db.Deploys.AnyAsync(d => d.Id == did, ct)) return Result<IReadOnlyList<Dependiente>>.NotFound("El diseño no existe.");
                comps = await db.Componentes.AsNoTracking().Where(c => c.DeployId == did).ToDictionaryAsync(c => c.Id, ct);
                repr = comps.Values.Where(c => c.EstadoCambio != EstadoCambio.Baja).ToDictionary(c => c.PiezaId);
                rels = await db.Relaciones.AsNoTracking().Where(r => r.DeployId == did && r.EstadoCambio != EstadoCambio.Baja).ToListAsync(ct);
            }
            else
            {
                repr = await vigencia.VersionesVigentesAsync();
                var deploys = repr.Values.Select(c => c.DeployId).Distinct().ToList();
                comps = await db.Componentes.AsNoTracking().Where(c => deploys.Contains(c.DeployId)).ToDictionaryAsync(c => c.Id, ct);
                var propios = repr.Values.Select(c => c.Id).ToList();
                rels = await db.Relaciones.AsNoTracking().Where(r => r.EstadoCambio != EstadoCambio.Baja && propios.Contains(r.OrigenId)).ToListAsync(ct);
            }
            rels = rels.Where(r => comps.ContainsKey(r.DestinoId) && repr.TryGetValue(comps[r.DestinoId].PiezaId, out _)).ToList();

            Guid Top(Guid id) { var c = comps[id]; while (c.ParentId is { } p && comps.TryGetValue(p, out var a)) c = a; return c.PiezaId; }
            HashSet<Guid> Cadena(Guid id)
            {
                var res = new HashSet<Guid>();
                for (var c = comps[id]; ; c = comps[c.ParentId!.Value]) { res.Add(c.PiezaId); if (c.ParentId is not { } p || !comps.ContainsKey(p)) break; }
                return res;
            }
            // Origen y destino de cada relación, ya reducidos: ancestro de primer nivel del origen y cadena del destino.
            var aristas = rels.Where(r => comps.ContainsKey(r.OrigenId)).Select(r => (Fuente: Top(r.OrigenId), Cadena: Cadena(r.DestinoId), r.Tipo)).ToList();

            // Ancestro de primer nivel de cada pieza (de su componente en este grafo).
            var topDe = comps.Values.GroupBy(c => c.PiezaId).ToDictionary(g => g.Key, g => Top(g.First().Id));
            var visitados = new HashSet<Guid> { piezaId, topDe.GetValueOrDefault(piezaId, piezaId) };
            var frontera = new List<Guid> { piezaId };
            var salida = new List<(Guid Pieza, int Nivel, List<string> Tipos)>();
            for (var nivel = 1; frontera.Count > 0 && (transitivo || nivel == 1); nivel++)
            {
                var sig = new List<Guid>();
                foreach (var f in frontera)
                {
                    var propio = topDe.GetValueOrDefault(f, f);
                    foreach (var g in aristas.Where(a => a.Cadena.Contains(f) && a.Fuente != propio).GroupBy(a => a.Fuente))
                    {
                        var i = salida.FindIndex(s => s.Pieza == g.Key);
                        if (i < 0)
                        {
                            if (!visitados.Add(g.Key)) continue;
                            salida.Add((g.Key, nivel, []));
                            sig.Add(g.Key);
                            i = salida.Count - 1;
                        }
                        else if (salida[i].Nivel != nivel) continue;
                        salida[i].Tipos.AddRange(g.Select(a => a.Tipo));
                    }
                }
                frontera = sig;
            }

            var ids = salida.Select(s => s.Pieza).ToList();
            var duenos = await (from pz in db.Piezas.AsNoTracking()
                                join p in db.Proyectos.AsNoTracking() on pz.ProyectoDuenoId equals p.Id
                                where ids.Contains(pz.Id)
                                select new { pz.Id, p.Nombre }).ToDictionaryAsync(x => x.Id, x => x.Nombre, ct);
            var res = salida.Select(s =>
            {
                var c = repr.TryGetValue(s.Pieza, out var r) ? r : comps.Values.First(x => x.PiezaId == s.Pieza);
                return new Dependiente(s.Pieza, c.Nombre, c.Tipo, duenos.GetValueOrDefault(s.Pieza, ""), s.Nivel, s.Tipos.Distinct().Order().ToList());
            }).OrderBy(d => d.Nivel).ThenBy(d => d.Nombre, StringComparer.OrdinalIgnoreCase).ToList();
            return Result<IReadOnlyList<Dependiente>>.Success(res);
        }
    }
}
