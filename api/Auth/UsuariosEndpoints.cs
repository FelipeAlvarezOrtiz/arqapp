using ArqApp.Datos;
using Microsoft.AspNetCore.Identity;

namespace ArqApp.Auth;

public record NuevoUsuario(string Email, string Nombre, string Password, string Rol);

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
            return Results.Created($"/api/usuarios/{u.Id}", new { id = u.Id });
        }).RequireAuthorization(Politicas.Administrar);
    }
}
