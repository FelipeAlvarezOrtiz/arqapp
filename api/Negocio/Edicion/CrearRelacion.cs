using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Edicion;

public sealed class CrearRelacion
{
    public sealed record CrearRelacionCommand(Guid OrigenId, Guid DestinoId, string? Tipo, int? Orden, JsonObject? Props);
    public sealed record CrearRelacionResponse(Guid Id);

    public sealed class Handler(AppDbContext db, Acceso acceso)
    {
        public async Task<Result<CrearRelacionResponse>> Handle(Guid deployId, CrearRelacionCommand c, CancellationToken ct)
        {
            var g = await acceso.DisenoEditableAsync(deployId, ct);
            if (!g.IsSuccess) return g.Como<CrearRelacionResponse>();

            var ids = new[] { c.OrigenId, c.DestinoId };
            var ext = await db.Componentes.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.DeployId, x.Tipo }).ToListAsync(ct);
            var origen = ext.FirstOrDefault(x => x.Id == c.OrigenId);
            var destino = ext.FirstOrDefault(x => x.Id == c.DestinoId);
            if (origen is null || destino is null) return Result<CrearRelacionResponse>.NotFound("El origen o el destino no existe.");
            if (origen.DeployId != deployId || destino.DeployId != deployId) return Result<CrearRelacionResponse>.Failure("El origen y el destino deben ser del mismo diseño.");

            var r = new Relacion
            {
                Id = Guid.NewGuid(), DeployId = deployId, OrigenId = c.OrigenId, DestinoId = c.DestinoId,
                Tipo = string.IsNullOrWhiteSpace(c.Tipo) ? TipoRelacion.Inferir(origen.Tipo, destino.Tipo) : c.Tipo.Trim(),
                Orden = c.Orden, Props = c.Props ?? [], EstadoCambio = EstadoCambio.Nuevo,
            };
            db.Relaciones.Add(r);
            await db.SaveChangesAsync(ct);
            return Result<CrearRelacionResponse>.Success(new(r.Id));
        }
    }
}
