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

    /// El as-is de un proyecto sin nada desplegado ya está en producción: se confirma directo (Borrador → Desplegado),
    /// con los mismos controles de Aprobar, para que sus piezas entren al catálogo sin el trámite del ciclo.
    public static async Task<bool> AsIsPorConfirmarAsync(AppDbContext db, Deploy d, CancellationToken ct) =>
        d.Estado == EstadoDeploy.Borrador
        && await db.Proyectos.AnyAsync(p => p.Id == d.ProyectoId && p.Origen == OrigenProyecto.AsIs, ct)
        && !await db.Deploys.AnyAsync(x => x.ProyectoId == d.ProyectoId && x.Estado == EstadoDeploy.Desplegado, ct);

    public sealed class Handler(AppDbContext db, Acceso acceso, CatalogoTipos cat, Vigencia vigencia, TimeProvider reloj)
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
            var confirmaAsIs = (a, b) == (EstadoDeploy.Borrador, EstadoDeploy.Desplegado) && await AsIsPorConfirmarAsync(db, d, ct);
            if (!permitida && !confirmaAsIs) return Result<Unit>.Conflict($"No se puede pasar de {a} a {b}.");
            // El Dev envía a revisión, la devuelve y confirma el as-is; aprobar, desplegar y reabrir es del JP del proyecto.
            var delDev = confirmaAsIs || (a, b) is (EstadoDeploy.Borrador, EstadoDeploy.EnRevision) or (EstadoDeploy.EnRevision, EstadoDeploy.Borrador);
            if (!await acceso.EditaAsync(d.ProyectoId, ct)) return Acceso.Prohibido<Unit>();
            if (!delDev && !await acceso.DirigeAsync(d.ProyectoId, ct))
                return Result<Unit>.Forbidden("Solo el JP del proyecto (o Administrador y Arquitecto) aprueba, despliega y reabre.");

            if (b == EstadoDeploy.Aprobado || confirmaAsIs)
            {
                var comps = await db.Componentes.AsNoTracking().Where(x => x.DeployId == deployId).ToListAsync(ct);
                var pendientes = Pendientes.Calcular(cat, comps);
                var sinCodigo = string.IsNullOrWhiteSpace(d.Codigo);
                if (sinCodigo || pendientes.Count > 0)
                    return Result<Unit>.Invalid((confirmaAsIs ? "No se puede confirmar el as-is" : "No se puede aprobar") + ": falta el código o hay campos obligatorios pendientes.", new BloqueoAprobacion(sinCodigo, pendientes));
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
