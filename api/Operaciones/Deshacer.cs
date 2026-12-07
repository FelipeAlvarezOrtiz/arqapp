using System.Text.Json.Nodes;
using ArqApp.Datos;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ArqApp.Operaciones;

public enum EstadoResultado { Hecho, NadaQueHacer, Rechazado }

public record ResultadoDeshacer(EstadoResultado Estado, string? Descripcion = null, string? BloqueadoPor = null);

/// Deshacer y rehacer por usuario y por grupo: cada uno deshace solo lo suyo, y nunca pisa un cambio ajeno.
public sealed class Deshacer(AppDbContext db, ContextoOperacion ctx, ArqApp.Negocio.EnVivo.AvisoCambios aviso)
{
    /// La vista salió del historial (es presentación): sus operaciones viejas quedan como historia y no se deshacen.
    private const string Vista = "vista";

    public async Task<ResultadoDeshacer> DeshacerAsync(Guid deployId, Guid usuarioId)
    {
        if (await Cerrado(deployId) is { } rechazo) return rechazo;
        var ultima = await db.Operaciones
            .Where(o => o.DeployId == deployId && o.UsuarioId == usuarioId && !o.Deshecha && o.Entidad != Vista)
            .OrderByDescending(o => o.Secuencia).FirstOrDefaultAsync();
        if (ultima is null) return new(EstadoResultado.NadaQueHacer, "No hay cambios tuyos para deshacer en este diseño.");

        var grupo = await db.Operaciones.Where(o => o.GrupoId == ultima.GrupoId && !o.Deshecha && o.Entidad != Vista)
            .OrderByDescending(o => o.Secuencia).ToListAsync();
        return await Aplicar(grupo, usuarioId, deshacer: true);
    }

    public async Task<ResultadoDeshacer> RehacerAsync(Guid deployId, Guid usuarioId)
    {
        if (await Cerrado(deployId) is { } rechazo) return rechazo;
        var propias = db.Operaciones.Where(o => o.DeployId == deployId && o.UsuarioId == usuarioId && o.Entidad != Vista);
        // Una operación nueva del usuario invalida todo lo que había deshecho antes.
        var ultimaVigente = await propias.Where(o => !o.Deshecha).MaxAsync(o => (long?)o.Secuencia) ?? 0;
        var siguiente = await propias.Where(o => o.Deshecha && o.Secuencia > ultimaVigente)
            .OrderBy(o => o.Secuencia).FirstOrDefaultAsync();
        if (siguiente is null) return new(EstadoResultado.NadaQueHacer, "No hay cambios tuyos para rehacer.");

        var grupo = await db.Operaciones.Where(o => o.GrupoId == siguiente.GrupoId && o.Deshecha && o.Entidad != Vista)
            .OrderBy(o => o.Secuencia).ToListAsync();
        return await Aplicar(grupo, usuarioId, deshacer: false);
    }

    /// Un diseño cerrado o desplegado es de solo lectura, también para deshacer.
    private async Task<ResultadoDeshacer?> Cerrado(Guid deployId)
    {
        var estado = await db.Deploys.Where(d => d.Id == deployId).Select(d => (EstadoDeploy?)d.Estado).SingleOrDefaultAsync();
        return estado is null or EstadoDeploy.Borrador or EstadoDeploy.EnRevision
            ? null
            : new(EstadoResultado.Rechazado, "El diseño está cerrado: reábrelo para deshacer o rehacer cambios.");
    }

    private async Task<ResultadoDeshacer> Aplicar(List<Operacion> grupo, Guid usuarioId, bool deshacer)
    {
        var accion = deshacer ? "deshacer" : "rehacer";
        if (grupo.Any(o => o.Entidad == "deploy" && o.Tipo == TipoOperacion.Crear))
            return new(EstadoResultado.Rechazado, "La creación de un diseño no se puede deshacer.");
        // Volver a cerrar un diseño por aquí saltaría las validaciones del ciclo de vida (código, pendientes, desactualizado):
        // solo se bloquea si el estado restaurado sería Aprobado, EnImplementacion o Desplegado.
        var cierra = grupo.Any(o => o.Entidad == "deploy" && o.Tipo == TipoOperacion.Modificar
            && !JsonNode.DeepEquals(o.Antes?["estado"], o.Despues?["estado"])
            && (deshacer ? o.Antes : o.Despues)?["estado"]?.GetValue<string>() is nameof(EstadoDeploy.Aprobado) or nameof(EstadoDeploy.EnImplementacion) or nameof(EstadoDeploy.Desplegado));
        if (cierra) return new(EstadoResultado.Rechazado, "Los cambios de estado que cierran el diseño no se deshacen: usa el ciclo de vida.");

        var ids = grupo.Select(o => o.EntidadId).Distinct().ToList();
        var max = grupo.Max(o => o.Secuencia);
        var otro = await db.Operaciones
            .Where(o => o.Secuencia > max && !o.Deshecha && o.UsuarioId != usuarioId && ids.Contains(o.EntidadId))
            .Select(o => (Guid?)o.UsuarioId).FirstOrDefaultAsync();
        if (otro is Guid u) return await Rechazo(u, accion);

        ctx.Suspendido = true;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            foreach (var op in grupo) // deshacer: más nueva primero; rehacer: más antigua primero
            {
                var tipo = RegistroOperaciones.Tipos[op.Entidad];
                var existente = await db.FindAsync(tipo, op.EntidadId);

                // La entidad debe estar tal como esta operación la dejó (deshacer) o la encontró (rehacer).
                // Cubre cualquier intercalado de deshacer/rehacer ajenos, no solo los cambios posteriores.
                var esperado = deshacer ? op.Despues : op.Antes;
                if (!Coincide(existente, esperado))
                {
                    db.ChangeTracker.Clear();
                    return await Rechazo(existente is null ? null : db.Entry(existente).Property("ModificadoPor").CurrentValue as Guid?, accion);
                }

                var (crear, foto) = (op.Tipo, deshacer) switch
                {
                    (TipoOperacion.Eliminar, true) or (TipoOperacion.Crear, false) => (true, deshacer ? op.Antes : op.Despues),
                    (TipoOperacion.Modificar, _) => (false, deshacer ? op.Antes : op.Despues),
                    _ => (false, null), // Crear deshecho / Eliminar rehecho: se borra
                };
                if (crear)
                    RegistroOperaciones.Aplicar(db.Add(Activator.CreateInstance(tipo)!), foto!, incluirClave: true);
                else if (foto is not null)
                    RegistroOperaciones.Aplicar(db.Entry(existente!), foto, incluirClave: false);
                else
                    db.Remove(existente!);
                op.Deshecha = deshacer;
            }
            try
            {
                // Un solo SaveChanges: EF ordena inserts y deletes según las llaves foráneas.
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException e) when ((e.InnerException as PostgresException)?.SqlState == PostgresErrorCodes.ForeignKeyViolation)
            {
                db.ChangeTracker.Clear();
                return new(EstadoResultado.Rechazado, $"No se puede {accion}: otro elemento depende de lo que cambiaría.");
            }
            await tx.CommitAsync();
            // Suspendido: RegistrarOperaciones no marcó el diseño; las demás personas igual deben recargar.
            aviso.Marcar(grupo[0].DeployId);
        }
        finally
        {
            ctx.Suspendido = false;
        }
        return new(EstadoResultado.Hecho, $"{(deshacer ? "Deshecho" : "Rehecho")}: {grupo.Count} cambio(s).");
    }

    private bool Coincide(object? existente, JsonObject? esperado) =>
        esperado is null
            ? existente is null
            : existente is not null && JsonNode.DeepEquals(RegistroOperaciones.Foto(db.Entry(existente), originales: false), esperado);

    private async Task<ResultadoDeshacer> Rechazo(Guid? usuario, string accion)
    {
        var nombre = usuario is Guid u ? await db.Users.Where(x => x.Id == u).Select(x => x.Nombre).SingleOrDefaultAsync() : null;
        var quien = nombre ?? "Otra persona";
        return new(EstadoResultado.Rechazado, $"{quien} modificó después lo mismo; no se puede {accion} sin pisar su cambio.", nombre);
    }
}
