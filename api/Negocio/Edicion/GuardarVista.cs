using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Edicion;

public sealed class GuardarVista
{
    public sealed record GuardarVistaCommand(Guid? ComponenteId, JsonObject Layout);

    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<Unit>> Handle(Guid deployId, GuardarVistaCommand c, CancellationToken ct)
        {
            // La vista es presentación (posiciones), no contenido: se puede ordenar en cualquier estado, también Desplegado.
            if (!await db.Deploys.AnyAsync(x => x.Id == deployId, ct)) return Result<Unit>.NotFound("El diseño no existe.");
            if (c.ComponenteId is { } cid && !await db.Componentes.AnyAsync(x => x.Id == cid && x.DeployId == deployId, ct))
                return Result<Unit>.Failure("El componente debe ser del mismo diseño.");

            var v = await db.Vistas.FirstOrDefaultAsync(x => x.DeployId == deployId && x.ComponenteId == c.ComponenteId, ct);
            if (v is null) db.Vistas.Add(new Vista { Id = Guid.NewGuid(), DeployId = deployId, ComponenteId = c.ComponenteId, Layout = c.Layout });
            else v.Layout = c.Layout;
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
