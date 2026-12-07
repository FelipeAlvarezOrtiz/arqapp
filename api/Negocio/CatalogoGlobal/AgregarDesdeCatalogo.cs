using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.CatalogoGlobal;

public sealed class AgregarDesdeCatalogo
{
    public sealed record AgregarDesdeCatalogoCommand(Guid PiezaId);
    public sealed record AgregarDesdeCatalogoResponse(Guid ComponenteId);

    public sealed class Handler(AppDbContext db, Acceso acceso, Vigencia vigencia, Copiador copiador)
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
            var g = await acceso.DisenoEditableAsync(deployId, ct);
            if (!g.IsSuccess) return g.Como<AgregarDesdeCatalogoResponse>();

            var vigentes = await vigencia.VersionesVigentesAsync();
            if (!vigentes.ContainsKey(c.PiezaId)) return Result<AgregarDesdeCatalogoResponse>.NotFound("La pieza no existe o está retirada.");

            var enDestino = await EnDestinoAsync(deployId, ct);
            if (enDestino.ContainsKey(c.PiezaId)) return Result<AgregarDesdeCatalogoResponse>.Conflict("Esta pieza ya está en el diseño.");

            // La pieza, sus destinos directos y la cadena de padres de todo ello.
            var versiones = await vigencia.CompletarAsync([c.PiezaId], vigentes);
            if (!versiones.Any(x => x.PiezaId == c.PiezaId))
                return Result<AgregarDesdeCatalogoResponse>.NotFound("La pieza no se puede agregar: cuelga de un componente retirado.");

            var mapa = await copiador.CopiarAsync(deployId, versiones, enDestino);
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
