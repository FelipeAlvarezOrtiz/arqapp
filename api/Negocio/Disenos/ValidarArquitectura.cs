using ArqApp.Catalogo;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using ArqApp.Negocio.Paquete;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Disenos;

/// Observación informativa: no bloquea la aprobación (los obligatorios ya los bloquea Pendientes).
public sealed record Hallazgo(Guid? ComponenteId, string Texto);

/// Revisa datos mínimos y reglas de coherencia del diseño ("este endpoint no accede a nada").
public sealed class ValidarArquitectura
{
    private static readonly HashSet<string> Pasos = ["datos", "rest", "publica", "correo"];
    private static readonly HashSet<string> ConCuerpo = ["POST", "PUT", "PATCH"];
    private static readonly HashSet<string> RaroEnSoap = ["PUT", "PATCH", "DELETE"];

    public sealed class Handler(AppDbContext db, CatalogoTipos cat, TimeProvider reloj)
    {
        public async Task<Result<IReadOnlyList<Hallazgo>>> Handle(Guid deployId, CancellationToken ct)
        {
            var d = await db.Deploys.AsNoTracking().FirstOrDefaultAsync(x => x.Id == deployId, ct);
            if (d is null) return Result<IReadOnlyList<Hallazgo>>.NotFound("El diseño no existe.");
            var comps = await db.Componentes.AsNoTracking().Where(c => c.DeployId == deployId).ToListAsync(ct);
            var rels = await db.Relaciones.AsNoTracking().Where(r => r.DeployId == deployId).ToListAsync(ct);
            var r = Revisar(cat, comps, rels);
            // Piezas de otros proyectos dados de baja o con obsolescencia programada.
            var deps = await (from c in db.Componentes.AsNoTracking()
                              join pz in db.Piezas.AsNoTracking() on c.PiezaId equals pz.Id
                              join p in db.Proyectos.AsNoTracking() on pz.ProyectoDuenoId equals p.Id
                              where c.DeployId == deployId && c.EstadoCambio != EstadoCambio.Baja && p.Id != d.ProyectoId
                                    && (p.DadoDeBajaEn != null || p.ObsolescenciaEl != null)
                              select new { p.Nombre, p.DadoDeBajaEn, p.ObsolescenciaEl }).Distinct().ToListAsync(ct);
            var hoy = Calendario.Hoy(reloj);
            foreach (var p in deps.OrderBy(x => x.Nombre, StringComparer.Ordinal))
                r.Add(new(null, p.DadoDeBajaEn is not null ? $"Usa piezas de `{p.Nombre}`, que está dado de baja."
                    : p.ObsolescenciaEl < hoy ? $"Usa piezas de `{p.Nombre}`, cuya baja estaba proyectada para el {p.ObsolescenciaEl:dd-MM-yyyy}."
                    : $"Usa piezas de `{p.Nombre}`, que se proyecta dar de baja el {p.ObsolescenciaEl:dd-MM-yyyy}."));
            return Result<IReadOnlyList<Hallazgo>>.Success(r);
        }
    }

    public static List<Hallazgo> Revisar(CatalogoTipos cat, List<Componente> comps, List<Relacion> rels)
    {
        var por = comps.ToDictionary(c => c.Id);
        var activos = comps.Where(c => c.EstadoCambio != EstadoCambio.Baja).OrderBy(c => c.Tipo, StringComparer.Ordinal).ThenBy(c => c.Nombre, StringComparer.Ordinal).ToList();
        var vivas = rels.Where(r => r.EstadoCambio != EstadoCambio.Baja && por.ContainsKey(r.OrigenId) && por.ContainsKey(r.DestinoId)).ToList();
        var ctrl = Controllers.PorEndpoint(comps, rels);
        var hijos = activos.ToLookup(c => c.ParentId);
        var t = (Componente c) => $"`{Modelo.Titulo(c)}`";
        var r = new List<Hallazgo>();

        var pend = Pendientes.Calcular(cat, comps);
        if (pend.Count > 0)
            r.Add(new(null, $"Faltan {pend.Values.Sum(x => x.Length)} datos obligatorios en {pend.Count} componentes: revisa Pendientes."));

        foreach (var c in activos)
        {
            switch (c.Tipo)
            {
                case "endpoint":
                {
                    if (!vivas.Any(x => x.OrigenId == c.Id && Pasos.Contains(x.Tipo)))
                        r.Add(new(c.Id, $"{t(c)} no accede a ninguna BD ni llama a otro servicio."));
                    var metodo = (Props.Texto(c.Props, "method") ?? "GET").ToUpperInvariant();
                    if (ConCuerpo.Contains(metodo) && !vivas.Any(x => x.OrigenId == c.Id && x.Tipo == "usa" && por[x.DestinoId].Tipo == "dto"))
                        r.Add(new(c.Id, $"{t(c)} no tiene DTO de entrada."));
                    if (c.ParentId is not { } pid || por[pid].Tipo != "api") break;
                    var api = por[pid];
                    var estilo = Props.Texto(api.Props, "estilo");
                    // Sin estilo declarado, solo se exige controller si la API ya tiene alguno.
                    if (estilo != "Minimal API" && !ctrl.ContainsKey(c.Id) && (estilo == "Controllers" || hijos[pid].Any(h => h.Tipo == "controller")))
                        r.Add(new(c.Id, $"{t(c)} debería colgar de un controller de `{api.Nombre}`."));
                    if (Props.Texto(api.Props, "protocolo") is "WCF (SOAP)" or "ASMX (SOAP)" && RaroEnSoap.Contains(metodo))
                        r.Add(new(c.Id, $"{t(c)} usa {metodo}, raro en una API SOAP como `{api.Nombre}`."));
                    break;
                }
                case "api":
                {
                    var ks = hijos[c.Id].ToList();
                    if (!ks.Any(h => h.Tipo == "endpoint")) r.Add(new(c.Id, $"La API {t(c)} no tiene endpoints."));
                    var estilo = Props.Texto(c.Props, "estilo");
                    if (estilo == "Controllers" && !ks.Any(h => h.Tipo == "controller"))
                        r.Add(new(c.Id, $"La API {t(c)} es de controllers y no tiene ninguno: agrega uno primero."));
                    if (estilo == "Minimal API" && ks.Any(h => h.Tipo == "controller"))
                        r.Add(new(c.Id, $"La API {t(c)} es Minimal API y tiene controllers: revisa el estilo."));
                    if (Props.Texto(c.Props, "acceso") is null && vivas.Any(x => x.Tipo == "datos" && (x.OrigenId == c.Id || EsDe(x.OrigenId, c.Id, por))))
                        r.Add(new(c.Id, $"La API {t(c)} accede a datos pero no indica el acceso a datos por defecto."));
                    break;
                }
                case "controller" when !ctrl.Values.Any(x => x.Id == c.Id):
                    r.Add(new(c.Id, $"El controller {t(c)} no tiene endpoints asociados."));
                    break;
                case "cola" when !vivas.Any(x => x.OrigenId == c.Id && x.Tipo == "consume"):
                    r.Add(new(c.Id, $"Nadie consume de la cola {t(c)}."));
                    break;
                case "tabla" or "vista" when c.EstadoCambio == EstadoCambio.Nuevo && !vivas.Any(x => x.DestinoId == c.Id && x.Tipo == "datos"):
                    r.Add(new(c.Id, $"La {cat.Etiqueta(c.Tipo).ToLowerInvariant()} nueva {t(c)} no la usa ningún componente."));
                    break;
            }
        }

        // Relaciones vivas que tocan algo dado de baja: quedarían rotas al desplegar.
        foreach (var x in vivas)
        {
            var (o, d) = (por[x.OrigenId], por[x.DestinoId]);
            if (o.EstadoCambio != EstadoCambio.Baja && d.EstadoCambio == EstadoCambio.Baja)
                r.Add(new(o.Id, $"{t(o)} sigue usando {t(d)}, que está dado de baja."));
        }
        return r;
    }

    private static bool EsDe(Guid id, Guid ancestro, Dictionary<Guid, Componente> por)
    {
        for (var c = por[id]; c.ParentId is { } p; c = por[p]) if (p == ancestro) return true;
        return false;
    }
}
