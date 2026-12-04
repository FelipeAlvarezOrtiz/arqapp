using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.CatalogoGlobal;

public sealed class AgregarDesdeCatalogo
{
    public sealed record AgregarDesdeCatalogoCommand(Guid PiezaId);
    public sealed record AgregarDesdeCatalogoResponse(Guid ComponenteId);

    public sealed class Handler(AppDbContext db, Vigencia vigencia, Copiador copiador, Candidatas candidatas)
    {
        public async Task<Result<AgregarDesdeCatalogoResponse>> Handle(Guid deployId, AgregarDesdeCatalogoCommand c, CancellationToken ct)
        {
            var r = await AgregarAsync(deployId, c, ct);
            if (r.IsSuccess) await db.SaveChangesAsync(ct);
            return r;
        }

        /// Como `Handle` pero sin guardar, para encadenar varias altas en un mismo request.
        public async Task<Result<AgregarDesdeCatalogoResponse>> AgregarAsync(Guid deployId, AgregarDesdeCatalogoCommand c, CancellationToken ct)
        {
            var g = await Guardas.DisenoEditableAsync(db, deployId, ct);
            if (!g.IsSuccess) return g.Como<AgregarDesdeCatalogoResponse>();

            var vigentes = await vigencia.VersionesVigentesAsync();
            if (!vigentes.TryGetValue(c.PiezaId, out var raiz)) return Result<AgregarDesdeCatalogoResponse>.NotFound("La pieza no existe o está retirada.");

            var enDestino = await EnDestinoAsync(deployId, ct);
            if (enDestino.ContainsKey(c.PiezaId)) return Result<AgregarDesdeCatalogoResponse>.Conflict("Esta pieza ya está en el diseño.");

            // La pieza y los destinos de sus relaciones salientes (versión vigente), cada uno con sus padres.
            var destinos = await db.Relaciones.AsNoTracking().Where(x => x.OrigenId == raiz.Id && x.EstadoCambio != EstadoCambio.Baja).Select(x => x.DestinoId).ToListAsync(ct);
            var piezaDestinos = await db.Componentes.AsNoTracking().Where(x => destinos.Contains(x.Id)).Select(x => x.PiezaId).ToListAsync(ct);
            var versiones = new Dictionary<Guid, Componente> { [raiz.PiezaId] = raiz };
            foreach (var p in piezaDestinos) if (vigentes.TryGetValue(p, out var v)) versiones[p] = v;
            for (var frontera = versiones.Values.ToList(); frontera.Count > 0;)
            {
                var anc = await candidatas.AncestrosAsync(frontera, ct);
                var siguiente = new List<Componente>();
                foreach (var v in frontera)
                    if (v.ParentId is { } p && anc.TryGetValue(p, out var a) && vigentes.TryGetValue(a.PiezaId, out var vp) && versiones.TryAdd(a.PiezaId, vp))
                        siguiente.Add(vp);
                frontera = siguiente;
            }

            var mapa = await copiador.CopiarAsync(deployId, versiones.Values.ToList(), enDestino);
            return Result<AgregarDesdeCatalogoResponse>.Success(new(mapa[c.PiezaId]));
        }

        /// Piezas del diseño, incluidas las agregadas en este mismo request y aún sin guardar.
        private async Task<Dictionary<Guid, Guid>> EnDestinoAsync(Guid deployId, CancellationToken ct)
        {
            var guardadas = await db.Componentes.AsNoTracking().Where(x => x.DeployId == deployId).Select(x => new { x.PiezaId, x.Id }).ToListAsync(ct);
            var d = guardadas.ToDictionary(x => x.PiezaId, x => x.Id);
            foreach (var x in db.Componentes.Local.Where(x => x.DeployId == deployId)) d[x.PiezaId] = x.Id;
            return d;
        }
    }
}
