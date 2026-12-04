using ArqApp.Datos;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Operaciones;

public enum EstadoResultado { Hecho, NadaQueHacer, Rechazado }

public record ResultadoDeshacer(EstadoResultado Estado, string? Descripcion = null, string? BloqueadoPor = null);

/// Deshacer y rehacer por usuario y por grupo: cada uno deshace solo lo suyo, y nunca pisa un cambio ajeno posterior.
public sealed class Deshacer(AppDbContext db, ContextoOperacion ctx)
{
    public async Task<ResultadoDeshacer> DeshacerAsync(Guid deployId, Guid usuarioId)
    {
        var ultima = await db.Operaciones
            .Where(o => o.DeployId == deployId && o.UsuarioId == usuarioId && !o.Deshecha)
            .OrderByDescending(o => o.Secuencia).FirstOrDefaultAsync();
        if (ultima is null) return new(EstadoResultado.NadaQueHacer, "No hay cambios tuyos para deshacer en este diseño.");

        var grupo = await db.Operaciones.Where(o => o.GrupoId == ultima.GrupoId && !o.Deshecha)
            .OrderByDescending(o => o.Secuencia).ToListAsync();
        return await Aplicar(grupo, usuarioId, deshacer: true);
    }

    public async Task<ResultadoDeshacer> RehacerAsync(Guid deployId, Guid usuarioId)
    {
        var propias = db.Operaciones.Where(o => o.DeployId == deployId && o.UsuarioId == usuarioId);
        // Una operación nueva del usuario invalida todo lo que había deshecho antes.
        var ultimaVigente = await propias.Where(o => !o.Deshecha).MaxAsync(o => (long?)o.Secuencia) ?? 0;
        var siguiente = await propias.Where(o => o.Deshecha && o.Secuencia > ultimaVigente)
            .OrderBy(o => o.Secuencia).FirstOrDefaultAsync();
        if (siguiente is null) return new(EstadoResultado.NadaQueHacer, "No hay cambios tuyos para rehacer.");

        var grupo = await db.Operaciones.Where(o => o.GrupoId == siguiente.GrupoId && o.Deshecha)
            .OrderBy(o => o.Secuencia).ToListAsync();
        return await Aplicar(grupo, usuarioId, deshacer: false);
    }

    private async Task<ResultadoDeshacer> Aplicar(List<Operacion> grupo, Guid usuarioId, bool deshacer)
    {
        var ids = grupo.Select(o => o.EntidadId).Distinct().ToList();
        var max = grupo.Max(o => o.Secuencia);
        var otro = await db.Operaciones
            .Where(o => o.Secuencia > max && !o.Deshecha && o.UsuarioId != usuarioId && ids.Contains(o.EntidadId))
            .Select(o => (Guid?)o.UsuarioId).FirstOrDefaultAsync();
        if (otro is Guid u)
        {
            var nombre = await db.Users.Where(x => x.Id == u).Select(x => x.Nombre).SingleAsync();
            return new(EstadoResultado.Rechazado, $"{nombre} modificó después lo mismo; no se puede {(deshacer ? "deshacer" : "rehacer")} sin pisar su cambio.", nombre);
        }

        ctx.Suspendido = true;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            foreach (var op in grupo) // deshacer: más nueva primero; rehacer: más antigua primero
            {
                var tipo = RegistroOperaciones.Tipos[op.Entidad];
                var existente = await db.FindAsync(tipo, op.EntidadId);
                var (crear, foto) = (op.Tipo, deshacer) switch
                {
                    (TipoOperacion.Eliminar, true) or (TipoOperacion.Crear, false) => (true, deshacer ? op.Antes : op.Despues),
                    (TipoOperacion.Modificar, _) => (false, deshacer ? op.Antes : op.Despues),
                    _ => (false, null), // Crear deshecho / Eliminar rehecho: se borra
                };
                if (crear)
                    RegistroOperaciones.Aplicar(db.Add(Activator.CreateInstance(tipo)!), foto!, incluirClave: true);
                else if (foto is not null && existente is not null)
                    RegistroOperaciones.Aplicar(db.Entry(existente), foto, incluirClave: false);
                else if (existente is not null)
                    db.Remove(existente);
                op.Deshecha = deshacer;
            }
            // Un solo SaveChanges: EF ordena inserts y deletes según las llaves foráneas.
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        finally
        {
            ctx.Suspendido = false;
        }
        return new(EstadoResultado.Hecho, $"{(deshacer ? "Deshecho" : "Rehecho")}: {grupo.Count} cambio(s).");
    }
}
