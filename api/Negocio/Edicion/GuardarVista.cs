using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using ArqApp.Negocio.EnVivo;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ArqApp.Negocio.Edicion;

/// Guarda solo lo que cambió del layout de un nivel, mezclado con lo guardado: así varias personas ordenan a la vez sin pisarse.
/// La vista es presentación, no modelo: no deja operación firmada (spec de presencia en vivo).
public sealed class GuardarVista
{
    /// Cambios: por sección (`nodos`, `puertos`, `tramos`, `etiquetas`), las entradas a poner; una entrada en null se borra.
    /// Una clave que no es objeto (p. ej. `orden`) se reemplaza; null en primer nivel la borra.
    public sealed record GuardarVistaCommand(Guid? ComponenteId, JsonObject Cambios);

    public sealed class Handler(AppDbContext db, Acceso acceso, IHubContext<DisenoHub> hub, IHttpContextAccessor http)
    {
        private const int Intentos = 3;

        public async Task<Result<Unit>> Handle(Guid deployId, GuardarVistaCommand c, CancellationToken ct)
        {
            // Se puede ordenar en cualquier estado, también Desplegado.
            if (await acceso.NoEditaDisenoAsync<Unit>(deployId, ct) is { } no) return no;
            if (c.ComponenteId is { } cid && !await db.Componentes.AnyAsync(x => x.Id == cid && x.DeployId == deployId, ct))
                return Result<Unit>.Failure("El componente debe ser del mismo diseño.");

            for (var i = 0; i < Intentos; i++)
            {
                var v = await db.Vistas.FirstOrDefaultAsync(x => x.DeployId == deployId && x.ComponenteId == c.ComponenteId, ct);
                if (v is null) db.Vistas.Add(v = new Vista { Id = Guid.NewGuid(), DeployId = deployId, ComponenteId = c.ComponenteId });
                v.Layout = Mezclar(v.Layout, c.Cambios);
                try
                {
                    await db.SaveChangesAsync(ct);
                    // Sin operación ni "Cambio": las demás personas aplican lo movido sin recargar el diseño.
                    var origen = http.HttpContext?.Request.Headers[AvisoCambios.Header].ToString();
                    var grupo = string.IsNullOrEmpty(origen) ? hub.Clients.Group(Presencia.Grupo(deployId)) : hub.Clients.GroupExcept(Presencia.Grupo(deployId), origen);
                    await grupo.SendAsync("Movido", c.ComponenteId, c.Cambios, ct);
                    return Result<Unit>.Success(Unit.Value);
                }
                // Otra persona guardó la misma vista entremedio (xmin), o creó la primera vista del nivel a la vez: se relee y se mezcla de nuevo.
                catch (Exception e) when (e is DbUpdateConcurrencyException || (e as DbUpdateException)?.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                {
                    db.ChangeTracker.Clear();
                }
            }
            return Result<Unit>.Conflict("No se pudo guardar el orden; vuelve a intentar.");
        }

        /// Devuelve un layout nuevo (EF detecta el cambio de la columna jsonb por comparación).
        public static JsonObject Mezclar(JsonObject layout, JsonObject cambios)
        {
            var r = layout.DeepClone().AsObject();
            foreach (var (k, valor) in cambios)
            {
                if (valor is null) r.Remove(k);
                else if (valor is JsonObject entradas)
                {
                    if (r[k] is not JsonObject seccion) r[k] = seccion = [];
                    foreach (var (id, e) in entradas)
                    {
                        if (e is null) seccion.Remove(id);
                        else seccion[id] = e.DeepClone();
                    }
                }
                else r[k] = valor.DeepClone();
            }
            return r;
        }
    }
}
