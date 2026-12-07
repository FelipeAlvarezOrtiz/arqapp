using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Operaciones;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Comun;

/// Permisos por proyecto (ADR 0014) del usuario que firma la request; vale igual para la web y para el MCP.
/// Administrador y Arquitecto pueden todo; JP y Dev, solo en los proyectos donde son miembros; QA, nada.
public sealed class Acceso(AppDbContext db, ContextoOperacion ctx)
{
    private string? _rol;

    public async Task<string?> RolAsync(CancellationToken ct = default)
    {
        if (_rol is not null || ctx.UsuarioId is not Guid u) return _rol;
        return _rol = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == u select r.Name).FirstOrDefaultAsync(ct);
    }

    private async Task<bool> MiembroAsync(Guid proyectoId, CancellationToken ct) =>
        ctx.UsuarioId is Guid u && await db.Miembros.AnyAsync(m => m.ProyectoId == proyectoId && m.UsuarioId == u && m.QuitadoEn == null, ct);

    /// Editar sus diseños: Administrador, Arquitecto, o JP/Dev miembro.
    public async Task<bool> EditaAsync(Guid proyectoId, CancellationToken ct = default) =>
        await RolAsync(ct) switch
        {
            Roles.Administrador or Roles.Arquitecto => true,
            Roles.JP or Roles.Dev => await MiembroAsync(proyectoId, ct),
            _ => false,
        };

    /// Aprobar, desplegar, reabrir y administrar sus devs: Administrador, Arquitecto, o JP miembro.
    public async Task<bool> DirigeAsync(Guid proyectoId, CancellationToken ct = default) =>
        await RolAsync(ct) switch
        {
            Roles.Administrador or Roles.Arquitecto => true,
            Roles.JP => await MiembroAsync(proyectoId, ct),
            _ => false,
        };

    public static Result<T> Prohibido<T>() => Result<T>.Forbidden("No eres miembro de este proyecto: puedes verlo, pero no editarlo.");

    /// El diseño, con seguimiento, si existe, el usuario lo edita y está abierto (Borrador o EnRevision).
    public async Task<Result<Deploy>> DisenoEditableAsync(Guid deployId, CancellationToken ct)
    {
        var d = await db.Deploys.FirstOrDefaultAsync(x => x.Id == deployId, ct);
        if (d is null) return Result<Deploy>.NotFound("El diseño no existe.");
        if (!await EditaAsync(d.ProyectoId, ct)) return Prohibido<Deploy>();
        if (d.Estado is not (EstadoDeploy.Borrador or EstadoDeploy.EnRevision))
            return Result<Deploy>.Conflict("El diseño está cerrado: reábrelo para editarlo.");
        return Result<Deploy>.Success(d);
    }

    /// Para los casos que no exigen diseño abierto: 404 si no existe, 403 si no lo edita, null si puede.
    public async Task<Result<T>?> NoEditaDisenoAsync<T>(Guid deployId, CancellationToken ct)
    {
        var p = await db.Deploys.Where(x => x.Id == deployId).Select(x => (Guid?)x.ProyectoId).FirstOrDefaultAsync(ct);
        if (p is null) return Result<T>.NotFound("El diseño no existe.");
        return await EditaAsync(p.Value, ct) ? null : Prohibido<T>();
    }
}
