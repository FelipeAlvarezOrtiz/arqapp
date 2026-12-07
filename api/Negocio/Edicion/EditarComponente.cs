using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Edicion;

public sealed class EditarComponente
{
    public sealed record EditarComponenteCommand(uint Version, string? Nombre, string? Descripcion, JsonObject? Props, Guid? AsignadoA, EstadoCambio? EstadoCambio, bool? QuitarAsignado = null);
    // Descripcion: "" la limpia (null = sin cambio). AsignadoA: QuitarAsignado=true lo limpia.

    public sealed class Handler(AppDbContext db, Acceso acceso)
    {
        public async Task<Result<Unit>> Handle(Guid id, EditarComponenteCommand c, CancellationToken ct)
        {
            var e = await db.Componentes.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (e is null) return Result<Unit>.NotFound("El componente no existe.");
            var g = await acceso.DisenoEditableAsync(e.DeployId, ct);
            if (!g.IsSuccess) return g.Como<Unit>();

            if (c.Nombre is not null && string.IsNullOrWhiteSpace(c.Nombre)) return Result<Unit>.Failure("El componente necesita un nombre.");
            if (c.EstadoCambio is { } est)
            {
                if (e.BaseId is null) return Result<Unit>.Failure("Solo un componente heredado puede darse de baja o restaurarse.");
                if (est == EstadoCambio.Nuevo) return Result<Unit>.Failure("Un componente heredado no puede pasar a Nuevo.");
                if (est != EstadoCambio.Baja && e.EstadoCambio == EstadoCambio.Baja && e.ParentId is { } p
                    && await db.Componentes.AnyAsync(x => x.Id == p && x.EstadoCambio == EstadoCambio.Baja, ct))
                    return Result<Unit>.Failure("No se puede restaurar: su contenedor está dado de baja. Restaura primero el contenedor.");
            }
            if (c.AsignadoA is { } u && !await db.Users.AnyAsync(x => x.Id == u, ct)) return Result<Unit>.Failure("El usuario asignado no existe.");

            db.Entry(e).Property(x => x.Version).OriginalValue = c.Version;
            var contenido = c.Nombre is not null || c.Descripcion is not null || c.Props is not null;
            if (c.Nombre is not null) e.Nombre = c.Nombre.Trim();
            if (c.Descripcion is not null) e.Descripcion = c.Descripcion;
            if (c.Props is not null) e.Props = c.Props;
            if (c.QuitarAsignado == true) e.AsignadoA = null;
            else if (c.AsignadoA is { } a) e.AsignadoA = a;
            if (c.EstadoCambio == EstadoCambio.Baja) await EliminarComponente.DarDeBajaAsync(db, e, ct); // en cascada, como DELETE
            else if (c.EstadoCambio is { } nuevo) e.EstadoCambio = nuevo;
            else if (contenido && e.BaseId is not null && e.EstadoCambio == EstadoCambio.Existente) e.EstadoCambio = EstadoCambio.Modificado;
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
