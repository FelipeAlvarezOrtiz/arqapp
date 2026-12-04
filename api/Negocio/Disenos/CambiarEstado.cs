using ArqApp.Catalogo;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Disenos;

public sealed record BloqueoAprobacion(bool SinCodigo, IReadOnlyDictionary<Guid, string[]> Pendientes);
/// Forma del 422 de "→ Aprobado" (ProblemDetails con `detalle`), declarada para que el cliente generado la conozca.
public sealed record ProblemaAprobacion(string? Type, string? Title, int? Status, string? Detail, BloqueoAprobacion Detalle);

public sealed class CambiarEstado
{
    public sealed record CambiarEstadoCommand(EstadoDeploy Estado);

    public sealed class Handler(AppDbContext db, CatalogoTipos cat, Vigencia vigencia, TimeProvider reloj)
    {
        public async Task<Result<Unit>> Handle(Guid deployId, CambiarEstadoCommand c, CancellationToken ct)
        {
            var d = await db.Deploys.FirstOrDefaultAsync(x => x.Id == deployId, ct);
            if (d is null) return Result<Unit>.NotFound("El diseño no existe.");
            var (a, b) = (d.Estado, c.Estado);
            var permitida = (a, b) switch
            {
                (EstadoDeploy.Borrador, EstadoDeploy.EnRevision) or (EstadoDeploy.EnRevision, EstadoDeploy.Borrador)
                    or (EstadoDeploy.EnRevision, EstadoDeploy.Aprobado) or (EstadoDeploy.Aprobado, EstadoDeploy.EnImplementacion)
                    or (EstadoDeploy.EnImplementacion, EstadoDeploy.Desplegado)
                    or (EstadoDeploy.Aprobado, EstadoDeploy.Borrador) or (EstadoDeploy.EnImplementacion, EstadoDeploy.Borrador) => true,
                _ => false,
            };
            if (!permitida) return Result<Unit>.Conflict($"No se puede pasar de {a} a {b}.");

            if (b == EstadoDeploy.Aprobado)
            {
                var comps = await db.Componentes.AsNoTracking().Where(x => x.DeployId == deployId).ToListAsync(ct);
                var pendientes = Pendientes.Calcular(cat, comps);
                var sinCodigo = string.IsNullOrWhiteSpace(d.Codigo);
                if (sinCodigo || pendientes.Count > 0)
                    return Result<Unit>.Invalid("No se puede aprobar: falta el código o hay campos obligatorios pendientes.", new BloqueoAprobacion(sinCodigo, pendientes));
            }
            if (b == EstadoDeploy.Desplegado)
            {
                if (await vigencia.DesactualizadoAsync(deployId))
                    return Result<Unit>.Conflict("El diseño está desactualizado: actualízalo antes de desplegar.");
                d.DesplegadoEn = reloj.GetUtcNow();
            }
            d.Estado = b;
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
