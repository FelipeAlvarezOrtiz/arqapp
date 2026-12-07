using System.Data;
using System.Security.Claims;
using ArqApp.Datos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ArqApp.Auth;

public record NuevaCuenta(string Email, string Nombre, string Password);
public record Credenciales(string Email, string Password);
public record UsuarioActual(Guid Id, string Email, string Nombre, string? Rol);

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth");

        // Solo funciona con la base vacía: la primera cuenta queda como Administrador y luego el registro se cierra.
        g.MapPost("/primera-cuenta", async (NuevaCuenta c, AppDbContext db, UserManager<Usuario> um) =>
        {
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                if (await db.Users.AnyAsync()) return Results.Problem("Ya existe una cuenta. Pide a un Administrador que te cree una.", statusCode: StatusCodes.Status409Conflict);
                var u = new Usuario { Id = Guid.NewGuid(), UserName = c.Email, Email = c.Email, Nombre = c.Nombre };
                var r = await um.CreateAsync(u, c.Password);
                if (!r.Succeeded) return Results.ValidationProblem(r.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
                var rol = await um.AddToRoleAsync(u, Roles.Administrador);
                if (!rol.Succeeded) return Results.ValidationProblem(rol.Errors.ToDictionary(e => e.Code, e => new[] { e.Description })); // la transacción se revierte al salir
                await tx.CommitAsync();
            }
            catch (Exception e) when ((e as PostgresException ?? e.InnerException as PostgresException)?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation)
            {
                return Results.Problem("Ya existe una cuenta. Pide a un Administrador que te cree una.", statusCode: StatusCodes.Status409Conflict); // otra primera cuenta ganó la carrera
            }
            return Results.Created("/api/auth/yo", null);
        }).RequireRateLimiting("login");

        g.MapPost("/login", async (Credenciales c, SignInManager<Usuario> sm) =>
        {
            var r = await sm.PasswordSignInAsync(c.Email, c.Password, isPersistent: false, lockoutOnFailure: true);
            if (r.Succeeded) return Results.Ok();
            if (r.IsLockedOut) return Results.Problem("Cuenta bloqueada temporalmente por intentos fallidos.", statusCode: StatusCodes.Status423Locked);
            return Results.Problem("Email o contraseña incorrectos.", statusCode: StatusCodes.Status401Unauthorized);
        }).RequireRateLimiting("login");

        g.MapPost("/logout", async (ClaimsPrincipal p, SignInManager<Usuario> sm, ArqApp.Negocio.EnVivo.Presencia presencia) =>
        {
            // La cookie es un ticket autocontenido: cambiar el sello la invalida en el servidor, no solo en el navegador.
            // Las conexiones en vivo no pasan por la cookie en cada mensaje: se cierran aquí.
            if (await sm.UserManager.GetUserAsync(p) is { } u) { await sm.UserManager.UpdateSecurityStampAsync(u); presencia.Cerrar(u.Id); }
            await sm.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        g.MapGet("/yo", async (ClaimsPrincipal p, UserManager<Usuario> um) =>
        {
            var u = await um.GetUserAsync(p);
            if (u is null) return Results.Unauthorized();
            return Results.Ok(new UsuarioActual(u.Id, u.Email!, u.Nombre, p.FindFirstValue(ClaimTypes.Role)));
        }).RequireAuthorization().Produces<UsuarioActual>().Produces(401);
    }
}
