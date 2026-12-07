using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Proyectos;

/// Quiénes han sido miembros del proyecto, activos o no: para saber a quién pedir ayuda. Lo ve cualquier sesión.
public sealed class HistorialMiembros
{
    /// Una fila por persona: Desde = la primera vez que la sumaron; Hasta = cuándo la quitaron por última vez (null si sigue activa).
    public sealed record Participante(Guid Id, string Nombre, string Rol, DateTimeOffset Desde, DateTimeOffset? Hasta, bool Activo);

    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<IReadOnlyList<Participante>>> Handle(Guid proyectoId, CancellationToken ct)
        {
            if (!await db.Proyectos.AnyAsync(p => p.Id == proyectoId, ct)) return Result<IReadOnlyList<Participante>>.NotFound("El proyecto no existe.");
            var filas = await (from m in db.Miembros.AsNoTracking()
                               join u in db.Users.AsNoTracking() on m.UsuarioId equals u.Id
                               join ur in db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                               join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                               where m.ProyectoId == proyectoId
                               select new { u.Id, u.Nombre, Rol = r.Name!, m.CreadoEn, m.QuitadoEn }).ToListAsync(ct);
            IReadOnlyList<Participante> lista = filas.GroupBy(f => f.Id).Select(g =>
                {
                    var activo = g.Any(f => f.QuitadoEn is null);
                    return new Participante(g.Key, g.First().Nombre, g.First().Rol, g.Min(f => f.CreadoEn), activo ? null : g.Max(f => f.QuitadoEn), activo);
                })
                .OrderByDescending(p => p.Activo).ThenBy(p => p.Nombre, StringComparer.CurrentCulture).ToList();
            return Result<IReadOnlyList<Participante>>.Success(lista);
        }
    }
}
