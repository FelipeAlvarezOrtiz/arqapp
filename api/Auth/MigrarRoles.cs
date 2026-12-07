using ArqApp.Datos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Auth;

/// Una sola vez (ADR 0014, parte 2): Editor pasa a Dev, miembro de todos los proyectos (nadie pierde lo que podía hacer);
/// Revisor y Lector pasan a QA. Después borra los roles viejos. Idempotente: sin roles viejos no hace nada.
public static class MigrarRoles
{
    private static readonly (string Viejo, string Nuevo)[] Mapa = [("Editor", Roles.Dev), ("Revisor", Roles.QA), ("Lector", Roles.QA)];

    public static async Task EjecutarAsync(IServiceProvider sp, TimeProvider reloj)
    {
        var rm = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var um = sp.GetRequiredService<UserManager<Usuario>>();
        var db = sp.GetRequiredService<AppDbContext>();
        foreach (var (viejo, nuevo) in Mapa)
        {
            var rol = await rm.FindByNameAsync(viejo);
            if (rol is null) continue;
            await using var tx = await db.Database.BeginTransactionAsync();
            var proyectos = viejo == "Editor" ? await db.Proyectos.Select(p => p.Id).ToListAsync() : [];
            foreach (var u in await um.GetUsersInRoleAsync(viejo))
            {
                Ok(await um.RemoveFromRoleAsync(u, viejo));
                Ok(await um.AddToRoleAsync(u, nuevo));
                foreach (var p in proyectos)
                    db.Miembros.Add(new MiembroProyecto { Id = Guid.NewGuid(), ProyectoId = p, UsuarioId = u.Id, CreadoPor = u.Id, CreadoEn = reloj.GetUtcNow() });
            }
            await db.SaveChangesAsync();
            Ok(await rm.DeleteAsync(rol));
            await tx.CommitAsync();
        }
    }

    private static void Ok(IdentityResult r)
    {
        if (!r.Succeeded) throw new InvalidOperationException("La migración de roles falló: " + string.Join("; ", r.Errors.Select(e => e.Description)));
    }
}
