using ArqApp.Datos;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Auth;

public record NuevoUsuario(string Email, string Nombre, string Password, string Rol);

public record UsuarioResumen(Guid Id, string Email, string Nombre, string Rol, bool Bloqueado);
public record UsuarioCreado(Guid Id);
public record Persona(Guid Id, string Nombre, string Rol);
/// Password: el Administrador fija una nueva (reseteo); pasa por los mismos validadores que al crear la cuenta.
public record CambioUsuario(string? Rol, bool? Bloqueado, string? Nombre = null, string? Password = null);

public static class UsuariosEndpoints
{
    public static void MapUsuarios(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/usuarios", async (NuevoUsuario n, UserManager<Usuario> um, AppDbContext db) =>
        {
            if (!Roles.Todos.Contains(n.Rol))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["rol"] = [$"Rol desconocido. Válidos: {string.Join(", ", Roles.Todos)}."] });
            await using var tx = await db.Database.BeginTransactionAsync();
            var u = new Usuario { Id = Guid.NewGuid(), UserName = n.Email, Email = n.Email, Nombre = n.Nombre };
            var r = await um.CreateAsync(u, n.Password);
            if (!r.Succeeded) return Results.ValidationProblem(r.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
            var rol = await um.AddToRoleAsync(u, n.Rol);
            if (!rol.Succeeded) return Results.ValidationProblem(rol.Errors.ToDictionary(e => e.Code, e => new[] { e.Description })); // la transacción se revierte al salir
            await tx.CommitAsync();
            return Results.Created($"/api/usuarios/{u.Id}", new UsuarioCreado(u.Id));
        }).RequireAuthorization(Politicas.Administrar)
          .Produces<UsuarioCreado>(201).ProducesValidationProblem();

        app.MapGet("/api/usuarios", async (AppDbContext db, TimeProvider reloj) =>
        {
            var ahora = reloj.GetUtcNow();
            var filas = await (from u in db.Users
                               join ur in db.UserRoles on u.Id equals ur.UserId
                               join r in db.Roles on ur.RoleId equals r.Id
                               orderby u.Nombre
                               select new { u.Id, u.Email, u.Nombre, Rol = r.Name, u.LockoutEnd }).ToListAsync();
            return filas.Select(f => new UsuarioResumen(f.Id, f.Email!, f.Nombre, f.Rol!, f.LockoutEnd > ahora)).ToList();
        }).RequireAuthorization(Politicas.Administrar)
          .Produces<List<UsuarioResumen>>();

        // Lista liviana para "Asignado a" y para sumar miembros: cualquier sesión, id, nombre y rol (sin correo).
        app.MapGet("/api/usuarios/personas", async (AppDbContext db, TimeProvider reloj) =>
        {
            var ahora = reloj.GetUtcNow();
            var filas = await (from u in db.Users.AsNoTracking()
                               join ur in db.UserRoles on u.Id equals ur.UserId
                               join r in db.Roles on ur.RoleId equals r.Id
                               orderby u.Nombre
                               select new { u.Id, u.Nombre, Rol = r.Name, u.LockoutEnd }).ToListAsync();
            return filas.Where(f => !(f.LockoutEnd > ahora)).Select(f => new Persona(f.Id, f.Nombre, f.Rol!)).ToList();
        }).RequireAuthorization()
          .Produces<List<Persona>>();

        app.MapPatch("/api/usuarios/{id:guid}", async (Guid id, CambioUsuario c, ClaimsPrincipal yo, UserManager<Usuario> um, AppDbContext db, ArqApp.Negocio.EnVivo.Presencia presencia) =>
        {
            if (c.Rol is not null && !Roles.Todos.Contains(c.Rol))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["rol"] = [$"Rol desconocido. Válidos: {string.Join(", ", Roles.Todos)}."] });
            var u = await um.FindByIdAsync(id.ToString());
            if (u is null) return Results.Problem("El usuario no existe.", statusCode: StatusCodes.Status404NotFound);
            var propio = yo.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString();
            if (propio && (c.Bloqueado == true || (c.Rol is not null && c.Rol != Roles.Administrador)))
                return Results.Problem("Un Administrador no puede quitarse su propio rol ni bloquearse.", statusCode: StatusCodes.Status409Conflict);
            if (c.Nombre is not null && c.Nombre.Trim() == "")
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["nombre"] = ["El nombre no puede quedar vacío."] });

            await using var tx = await db.Database.BeginTransactionAsync();
            if (c.Rol is not null)
            {
                var actuales = await um.GetRolesAsync(u);
                if (!actuales.SequenceEqual([c.Rol]))
                {
                    var q = await um.RemoveFromRolesAsync(u, actuales);
                    var a = q.Succeeded ? await um.AddToRoleAsync(u, c.Rol) : q;
                    if (!a.Succeeded) return Results.ValidationProblem(a.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
                }
            }
            if (c.Bloqueado is { } b)
            {
                var l = await um.SetLockoutEndDateAsync(u, b ? DateTimeOffset.MaxValue : null);
                // Bloquear no cambia el sello: sin esto, la cookie de una cuenta bloqueada seguía sirviendo hasta vencer.
                if (l.Succeeded && b) l = await um.UpdateSecurityStampAsync(u);
                if (!l.Succeeded) return Results.ValidationProblem(l.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
            }
            if (c.Nombre is not null)
            {
                u.Nombre = c.Nombre.Trim();
                var n = await um.UpdateAsync(u);
                if (!n.Succeeded) return Results.ValidationProblem(n.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
            }
            if (c.Password is not null)
            {
                // Se valida antes de quitar la actual, para no dejar la cuenta sin contraseña.
                foreach (var v in um.PasswordValidators)
                {
                    var val = await v.ValidateAsync(um, u, c.Password);
                    if (!val.Succeeded) return Results.ValidationProblem(val.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
                }
                var q = await um.RemovePasswordAsync(u);
                var a = q.Succeeded ? await um.AddPasswordAsync(u, c.Password) : q;
                if (!a.Succeeded) return Results.ValidationProblem(a.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
            }
            await tx.CommitAsync();
            if (c.Bloqueado == true) presencia.Cerrar(id);
            else if (c.Rol is not null) await presencia.ReevaluarAsync(id);
            return Results.NoContent();
        }).RequireAuthorization(Politicas.Administrar)
          .Produces(204).ProducesProblem(404).ProducesProblem(409).ProducesValidationProblem();
    }
}
