using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.CatalogoGlobal;

public sealed class BuscarDuplicados
{
    public sealed class Handler(AppDbContext db, Candidatas candidatas)
    {
        /// `method` solo cuenta para los endpoints.
        public async Task<Result<IReadOnlyList<PiezaCatalogo>>> Handle(Guid deployId, string tipo, string nombre, Guid? parentId, string? method, CancellationToken ct)
        {
            if (!await db.Deploys.AnyAsync(d => d.Id == deployId, ct)) return Result<IReadOnlyList<PiezaCatalogo>>.NotFound("El diseño no existe.");
            Guid? piezaPadre = null;
            if (parentId is { } p)
            {
                piezaPadre = await db.Componentes.Where(c => c.Id == p && c.DeployId == deployId).Select(c => (Guid?)c.PiezaId).FirstOrDefaultAsync(ct);
                if (piezaPadre is null) return Result<IReadOnlyList<PiezaCatalogo>>.NotFound("El padre no existe en el diseño.");
            }

            var clave = Normalizar.Nombre(tipo, nombre, new JsonObject { ["method"] = method });
            var propias = await db.Componentes.Where(c => c.DeployId == deployId).Select(c => c.PiezaId).ToListAsync(ct);
            var lista = (await candidatas.ListarAsync(tipo, ct))
                .Where(x => !propias.Contains(x.C.PiezaId) && Normalizar.Nombre(x.C.Tipo, x.C.Nombre, x.C.Props) == clave).ToList();
            if (piezaPadre is not null)
            {
                var anc = await candidatas.AncestrosAsync(lista.Select(x => x.C), ct);
                lista = lista.Where(x => x.C.ParentId is { } pp && anc.TryGetValue(pp, out var a) && a.PiezaId == piezaPadre).ToList();
            }
            return Result<IReadOnlyList<PiezaCatalogo>>.Success(await candidatas.ArmarAsync(lista, ct));
        }
    }
}
