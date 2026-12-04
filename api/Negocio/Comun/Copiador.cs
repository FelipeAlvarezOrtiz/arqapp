using ArqApp.Datos;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Comun;

/// Copia versiones de piezas a un DEPLOY, reconectando padres y relaciones por pieza. No guarda: lo hace el handler.
public sealed class Copiador(AppDbContext db)
{
    /// Devuelve pieza → id del componente nuevo (incluye `yaEnDestino`). Sin padre en el mapa, la versión no se copia.
    public async Task<Dictionary<Guid, Guid>> CopiarAsync(Guid deployDestino, IReadOnlyList<Componente> versiones,
        IReadOnlyDictionary<Guid, Guid>? yaEnDestino = null)
    {
        var resultado = new Dictionary<Guid, Guid>(yaEnDestino ?? new Dictionary<Guid, Guid>());
        var padres = versiones.Where(v => v.ParentId is not null).Select(v => v.ParentId!.Value).Distinct().ToList();
        var piezaDePadre = await db.Componentes.AsNoTracking().Where(c => padres.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.PiezaId);

        var pendientes = versiones.Where(v => !resultado.ContainsKey(v.PiezaId)).ToList();
        var nuevas = new List<Componente>();
        for (var avanzo = true; avanzo && pendientes.Count > 0;)
        {
            avanzo = false;
            foreach (var v in pendientes.ToList())
            {
                Guid? parent = null;
                if (v.ParentId is { } p)
                {
                    if (!piezaDePadre.TryGetValue(p, out var piezaPadre) || !resultado.TryGetValue(piezaPadre, out var idPadre)) continue;
                    parent = idPadre;
                }
                var n = new Componente
                {
                    Id = Guid.NewGuid(), DeployId = deployDestino, PiezaId = v.PiezaId, BaseId = v.Id, ParentId = parent,
                    Tipo = v.Tipo, Nombre = v.Nombre, Descripcion = v.Descripcion, EstadoCambio = EstadoCambio.Existente,
                    Props = (System.Text.Json.Nodes.JsonObject)v.Props.DeepClone(), Orden = v.Orden,
                };
                db.Componentes.Add(n);
                nuevas.Add(v);
                resultado[v.PiezaId] = n.Id;
                pendientes.Remove(v);
                avanzo = true;
            }
        }

        var ids = nuevas.Select(v => v.Id).ToList();
        var rels = await db.Relaciones.AsNoTracking().Where(r => ids.Contains(r.OrigenId) && r.EstadoCambio != EstadoCambio.Baja).ToListAsync();
        var destinos = rels.Select(r => r.DestinoId).Distinct().ToList();
        var piezaDeDestino = await db.Componentes.AsNoTracking().Where(c => destinos.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.PiezaId);
        var origenes = nuevas.ToDictionary(v => v.Id, v => resultado[v.PiezaId]);
        foreach (var r in rels)
        {
            if (!piezaDeDestino.TryGetValue(r.DestinoId, out var pz) || !resultado.TryGetValue(pz, out var destino)) continue;
            db.Relaciones.Add(new Relacion
            {
                Id = Guid.NewGuid(), DeployId = deployDestino, OrigenId = origenes[r.OrigenId], DestinoId = destino, Tipo = r.Tipo,
                Orden = r.Orden, Props = (System.Text.Json.Nodes.JsonObject)r.Props.DeepClone(), EstadoCambio = EstadoCambio.Existente,
            });
        }
        return resultado;
    }
}
