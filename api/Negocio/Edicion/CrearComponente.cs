using System.Text.Json.Nodes;
using ArqApp.Catalogo;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Edicion;

public sealed class CrearComponente
{
    public sealed record CrearComponenteCommand(string Tipo, string Nombre, Guid? ParentId, string? Descripcion, JsonObject? Props);
    public sealed record CrearComponenteResponse(Guid Id, Guid PiezaId);

    public sealed class Handler(AppDbContext db, Acceso acceso, CatalogoTipos catalogo, TimeProvider reloj)
    {
        public async Task<Result<CrearComponenteResponse>> Handle(Guid deployId, CrearComponenteCommand c, CancellationToken ct)
        {
            var g = await acceso.DisenoEditableAsync(deployId, ct);
            if (!g.IsSuccess) return g.Como<CrearComponenteResponse>();
            if (!catalogo.Existe(c.Tipo)) return Result<CrearComponenteResponse>.Failure($"El tipo {c.Tipo} no existe en el catálogo.");
            if (string.IsNullOrWhiteSpace(c.Nombre)) return Result<CrearComponenteResponse>.Failure("El componente necesita un nombre.");

            string? tipoPadre = null;
            if (c.ParentId is { } pid)
            {
                var padre = await db.Componentes.AsNoTracking().Where(x => x.Id == pid).Select(x => new { x.DeployId, x.Tipo }).FirstOrDefaultAsync(ct);
                if (padre is null) return Result<CrearComponenteResponse>.NotFound("El padre no existe.");
                if (padre.DeployId != deployId) return Result<CrearComponenteResponse>.Failure("El padre debe ser del mismo diseño.");
                tipoPadre = padre.Tipo;
            }
            if (!catalogo.HijosPermitidos(tipoPadre).Contains(c.Tipo))
                return Result<CrearComponenteResponse>.Failure($"Un {c.Tipo} no puede ir dentro de {tipoPadre ?? "el lienzo de arquitectura"}.");

            var pieza = new Pieza { Id = Guid.NewGuid(), Tipo = c.Tipo, ProyectoDuenoId = g.Value!.ProyectoId, CreadoEn = reloj.GetUtcNow() };
            var hermanos = db.Componentes.Where(x => x.DeployId == deployId && x.ParentId == c.ParentId);
            var orden = await hermanos.AnyAsync(ct) ? await hermanos.MaxAsync(x => x.Orden, ct) + 1 : 0;
            var comp = new Componente
            {
                Id = Guid.NewGuid(), DeployId = deployId, PiezaId = pieza.Id, ParentId = c.ParentId, Tipo = c.Tipo, Nombre = c.Nombre.Trim(),
                Descripcion = c.Descripcion, EstadoCambio = EstadoCambio.Nuevo, Props = c.Props ?? [], Orden = orden,
            };
            db.Piezas.Add(pieza);
            db.Componentes.Add(comp);
            await db.SaveChangesAsync(ct);
            return Result<CrearComponenteResponse>.Success(new(comp.Id, pieza.Id));
        }
    }
}
