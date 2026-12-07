using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using ArqApp.Operaciones;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Proyectos;

/// Suma o quita un miembro (JP o Dev) de un proyecto. Administrador y Arquitecto asignan a cualquiera; el JP del proyecto, solo devs.
/// Nada se borra: quitar marca quién y cuándo; volver a sumar crea una pertenencia nueva.
public sealed class Miembros
{
    public sealed class Handler(AppDbContext db, Acceso acceso, ContextoOperacion firma, TimeProvider reloj, ArqApp.Negocio.EnVivo.Presencia presencia)
    {
        public async Task<Result<Unit>> Agregar(Guid proyectoId, Guid usuarioId, CancellationToken ct)
        {
            var permiso = await PermisoAsync(proyectoId, usuarioId, ct);
            if (!permiso.IsSuccess) return permiso;
            if (!await db.Miembros.AnyAsync(m => m.ProyectoId == proyectoId && m.UsuarioId == usuarioId && m.QuitadoEn == null, ct))
            {
                db.Miembros.Add(new MiembroProyecto { Id = Guid.NewGuid(), ProyectoId = proyectoId, UsuarioId = usuarioId, CreadoEn = reloj.GetUtcNow() });
                await db.SaveChangesAsync(ct);
                await presencia.ReevaluarAsync(usuarioId, ct); // si tenía un diseño del proyecto abierto, puede pasar a editar
            }
            return permiso;
        }

        public async Task<Result<Unit>> Quitar(Guid proyectoId, Guid usuarioId, CancellationToken ct)
        {
            var permiso = await PermisoAsync(proyectoId, usuarioId, ct);
            if (!permiso.IsSuccess) return permiso;
            var vigente = await db.Miembros.FirstOrDefaultAsync(m => m.ProyectoId == proyectoId && m.UsuarioId == usuarioId && m.QuitadoEn == null, ct);
            if (vigente is not null)
            {
                vigente.QuitadoEn = reloj.GetUtcNow();
                vigente.QuitadoPor = firma.UsuarioId;
                await db.SaveChangesAsync(ct);
                await presencia.ReevaluarAsync(usuarioId, ct); // sus diseños abiertos del proyecto pasan a solo lectura
            }
            return permiso;
        }

        private async Task<Result<Unit>> PermisoAsync(Guid proyectoId, Guid usuarioId, CancellationToken ct)
        {
            if (!await db.Proyectos.AnyAsync(p => p.Id == proyectoId, ct)) return Result<Unit>.NotFound("El proyecto no existe.");
            var rol = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == usuarioId select r.Name).FirstOrDefaultAsync(ct);
            if (rol is null) return Result<Unit>.NotFound("El usuario no existe.");
            if (!Roles.Miembros.Contains(rol)) return Result<Unit>.Failure($"Solo JP y Dev son miembros de un proyecto; un {rol} no lo necesita o no edita.");
            var mio = await acceso.RolAsync(ct);
            if (mio is Roles.Administrador or Roles.Arquitecto) return Result<Unit>.Success(Unit.Value);
            if (rol == Roles.Dev && await acceso.DirigeAsync(proyectoId, ct)) return Result<Unit>.Success(Unit.Value);
            return Result<Unit>.Forbidden("Solo el JP del proyecto suma o quita devs; los JP los asignan Administrador y Arquitecto.");
        }
    }
}
