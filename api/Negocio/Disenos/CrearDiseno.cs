using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Nodes;

namespace ArqApp.Negocio.Disenos;

public sealed class CrearDiseno
{
    public sealed record CrearDisenoCommand(string Nombre);
    public sealed record CrearDisenoResponse(Guid DisenoId);

    public sealed class Handler(AppDbContext db, Acceso acceso, Vigencia vigencia, Copiador copiador, TimeProvider reloj)
    {
        public async Task<Result<CrearDisenoResponse>> Handle(Guid proyectoId, CrearDisenoCommand c, CancellationToken ct)
        {
            var proyecto = await db.Proyectos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == proyectoId, ct);
            if (proyecto is null) return Result<CrearDisenoResponse>.NotFound("El proyecto no existe.");
            if (!await acceso.EditaAsync(proyectoId, ct)) return Acceso.Prohibido<CrearDisenoResponse>();
            if (proyecto.DadoDeBajaEn is not null) return Result<CrearDisenoResponse>.Conflict("El proyecto está dado de baja.");
            if (string.IsNullOrWhiteSpace(c.Nombre)) return Result<CrearDisenoResponse>.Failure("El diseño necesita un nombre.");

            var d = new Deploy
            {
                Id = Guid.NewGuid(), ProyectoId = proyectoId, Nombre = c.Nombre.Trim(), Estado = EstadoDeploy.Borrador,
                Fecha = Calendario.Hoy(reloj), CreadoEn = reloj.GetUtcNow(),
            };
            db.Deploys.Add(d);
            var mapa = await copiador.CopiarAsync(d.Id, await vigencia.MapaVigenteAsync(proyectoId));
            await CopiarVistasAsync(proyectoId, d.Id, mapa, ct);
            await db.SaveChangesAsync(ct);
            return Result<CrearDisenoResponse>.Success(new(d.Id));
        }

        /// Las vistas del último desplegado, con ids (componente y claves de `layout.nodos`) remapeados vía pieza.
        private async Task CopiarVistasAsync(Guid proyectoId, Guid destino, Dictionary<Guid, Guid> mapa, CancellationToken ct)
        {
            var ultimo = await vigencia.UltimoDesplegadoAsync(proyectoId);
            if (ultimo is null) return;
            var nuevoDe = (await db.Componentes.AsNoTracking().Where(c => c.DeployId == ultimo.Id).Select(c => new { c.Id, c.PiezaId }).ToListAsync(ct))
                .Where(c => mapa.ContainsKey(c.PiezaId)).ToDictionary(c => c.Id.ToString(), c => mapa[c.PiezaId]);
            foreach (var v in await db.Vistas.AsNoTracking().Where(v => v.DeployId == ultimo.Id).ToListAsync(ct))
            {
                if (v.ComponenteId is { } cid && !nuevoDe.ContainsKey(cid.ToString())) continue;
                var layout = (JsonObject)v.Layout.DeepClone();
                if (layout["nodos"] is JsonObject nodos)
                {
                    var remapeados = new JsonObject();
                    foreach (var (k, valor) in nodos.ToList())
                        if (nuevoDe.TryGetValue(k, out var nuevo)) remapeados[nuevo.ToString()] = valor?.DeepClone();
                    layout["nodos"] = remapeados;
                }
                db.Vistas.Add(new Vista
                {
                    Id = Guid.NewGuid(), DeployId = destino, Layout = layout,
                    ComponenteId = v.ComponenteId is { } c ? nuevoDe[c.ToString()] : null,
                });
            }
        }
    }
}
