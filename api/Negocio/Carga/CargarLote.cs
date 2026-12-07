using System.Text.Json.Nodes;
using ArqApp.Catalogo;
using ArqApp.Datos;
using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Carga;

public sealed record ElementoLote(string Clave, string Tipo, string Nombre, string? Padre, Guid? PiezaId, string? Descripcion, JsonObject? Props);
public sealed record RelacionLote(string Origen, string Destino, string? Tipo, int? Orden, JsonObject? Props);
public sealed record LoteCarga(Guid DeployId, IReadOnlyList<ElementoLote> Componentes, IReadOnlyList<RelacionLote> Relaciones, string? Orden = null);
public sealed record ResultadoCarga(int Creados, int Actualizados, int SinCambios, int RelacionesCreadas, IReadOnlyList<string> NoIncluidos, IReadOnlyList<string> Avisos);

/// Carga un as-is (o una recarga) completo en una sola llamada: valida todo, aplica todo o nada.
public sealed class CargarLote
{
    private const int Maximo = 2000;
    internal static readonly string[] Prohibidas = ["password", "pwd", "secret", "token", "connectionstring"];

    public sealed class Handler(AppDbContext db, Acceso acceso, CatalogoTipos cat, Vigencia vigencia, AgregarDesdeCatalogo.Handler agregar, BuscarDuplicados.Handler duplicados, TimeProvider reloj)
    {
        public async Task<Result<ResultadoCarga>> Handle(LoteCarga lote, CancellationToken ct)
        {
            var g = await acceso.DisenoEditableAsync(lote.DeployId, ct);
            if (!g.IsSuccess) return g.Como<ResultadoCarga>();
            var deploy = g.Value!;

            var vigentes = await vigencia.VersionesVigentesAsync();
            var errores = Validar(lote, vigentes);
            if (errores.Count > 0) return Rechazo(errores);

            var inicial = await db.Componentes.Where(c => c.DeployId == deploy.Id).ToListAsync(ct); // con seguimiento
            var idsIniciales = inicial.Select(c => c.Id).ToHashSet();
            var esAsIs = !await db.Deploys.AnyAsync(d => d.ProyectoId == deploy.ProyectoId && d.Estado == EstadoDeploy.Desplegado, ct);
            var estadoNuevo = esAsIs ? EstadoCambio.Existente : EstadoCambio.Nuevo;
            IEnumerable<Componente> Locales() => db.Componentes.Local.Where(c => c.DeployId == deploy.Id);

            var porClave = new Dictionary<string, Componente>();
            var tocados = new HashSet<Guid>();
            var creadas = new List<(ElementoLote E, Componente C)>();
            int creados = 0, actualizados = 0, sinCambios = 0;

            foreach (var e in Ordenar(lote.Componentes))
            {
                if (e.PiezaId is { } pid)
                {
                    var ya = Locales().FirstOrDefault(c => c.PiezaId == pid);
                    if (ya is null)
                    {
                        var r = await agregar.AgregarAsync(deploy.Id, new(pid), ct);
                        if (!r.IsSuccess) { errores.Add($"[{e.Clave}] {r.Error}"); continue; }
                        ya = Locales().First(c => c.Id == r.Value!.ComponenteId);
                        creados++;
                    }
                    else sinCambios++;
                    porClave[e.Clave] = ya;
                    tocados.Add(ya.Id);
                    continue;
                }

                var padre = e.Padre is null ? null : porClave[e.Padre];
                var props = e.Props ?? [];
                var clave = Normalizar.Nombre(e.Tipo, e.Nombre, props);
                var existente = Locales().FirstOrDefault(c => c.Tipo == e.Tipo && c.ParentId == padre?.Id && c.EstadoCambio != EstadoCambio.Baja
                    && Normalizar.Nombre(c.Tipo, c.Nombre, c.Props) == clave);
                if (existente is not null)
                {
                    var cambio = false;
                    if (e.Descripcion is not null && e.Descripcion != existente.Descripcion) { existente.Descripcion = e.Descripcion; cambio = true; }
                    cambio |= Fusionar(existente.Props, props);
                    if (cambio) { if (existente.EstadoCambio == EstadoCambio.Existente) existente.EstadoCambio = EstadoCambio.Modificado; actualizados++; }
                    else sinCambios++;
                    porClave[e.Clave] = existente;
                    tocados.Add(existente.Id);
                    continue;
                }

                var pieza = new Pieza { Id = Guid.NewGuid(), Tipo = e.Tipo, ProyectoDuenoId = deploy.ProyectoId, CreadoEn = reloj.GetUtcNow() };
                var hermanos = Locales().Where(c => c.ParentId == padre?.Id).Select(c => c.Orden).ToList();
                var nuevo = new Componente
                {
                    Id = Guid.NewGuid(), DeployId = deploy.Id, PiezaId = pieza.Id, ParentId = padre?.Id, Tipo = e.Tipo, Nombre = e.Nombre.Trim(),
                    Descripcion = e.Descripcion, EstadoCambio = estadoNuevo, Props = (JsonObject)props.DeepClone(), Orden = hermanos.Count == 0 ? 0 : hermanos.Max() + 1,
                };
                db.Piezas.Add(pieza);
                db.Componentes.Add(nuevo);
                porClave[e.Clave] = nuevo;
                tocados.Add(nuevo.Id);
                creadas.Add((e, nuevo));
                creados++;
            }
            if (errores.Count > 0) return Descartar(errores);

            await db.Relaciones.Where(r => r.DeployId == deploy.Id).LoadAsync(ct);
            int relCreadas = 0;
            foreach (var r in lote.Relaciones)
            {
                var o = porClave[r.Origen];
                var d = porClave[r.Destino];
                var tipo = string.IsNullOrWhiteSpace(r.Tipo) ? TipoRelacion.Inferir(o.Tipo, d.Tipo) : r.Tipo.Trim();
                var props = r.Props ?? [];
                var ex = db.Relaciones.Local.FirstOrDefault(x => x.DeployId == deploy.Id && x.OrigenId == o.Id && x.DestinoId == d.Id && x.Tipo == tipo && x.EstadoCambio != EstadoCambio.Baja);
                if (ex is null)
                {
                    db.Relaciones.Add(new Relacion
                    {
                        Id = Guid.NewGuid(), DeployId = deploy.Id, OrigenId = o.Id, DestinoId = d.Id, Tipo = tipo, Orden = r.Orden,
                        Props = (JsonObject)props.DeepClone(), EstadoCambio = estadoNuevo,
                    });
                    relCreadas++;
                    continue;
                }
                var cambio = false;
                if (r.Orden is { } orden && orden != ex.Orden) { ex.Orden = orden; cambio = true; }
                cambio |= Fusionar(ex.Props, props);
                if (cambio) { if (ex.EstadoCambio == EstadoCambio.Existente) ex.EstadoCambio = EstadoCambio.Modificado; actualizados++; }
            }

            var rutas = Locales().ToDictionary(c => c.Id);
            string Ruta(Componente c) => string.Join(" › ", Cadena(c).Reverse().Select(x => x.Nombre));
            IEnumerable<Componente> Cadena(Componente c)
            {
                for (Componente? x = c; x is not null; x = x.ParentId is { } p && rutas.TryGetValue(p, out var y) ? y : null) yield return x;
            }
            var noIncluidos = inicial.Where(c => !tocados.Contains(c.Id) && c.EstadoCambio != EstadoCambio.Baja).Select(Ruta).Order().ToList();

            // Orden del lienzo raíz: solo en la carga inicial (sin posiciones guardadas); lo aplica el editor al abrir.
            var vista = await db.Vistas.FirstOrDefaultAsync(v => v.DeployId == deploy.Id && v.ComponenteId == null, ct);
            if (vista?.Layout["nodos"] is not JsonObject { Count: > 0 })
            {
                var layout = vista is null ? new JsonObject() : (JsonObject)vista.Layout.DeepClone();
                layout["orden"] = lote.Orden ?? "columnas";
                if (vista is null) db.Vistas.Add(new Vista { Id = Guid.NewGuid(), DeployId = deploy.Id, Layout = layout });
                else vista.Layout = layout; // instancia nueva: EF no detecta cambios dentro del mismo JsonObject
            }

            await db.SaveChangesAsync(ct); // una sola transacción y un solo grupo de operaciones

            var avisos = new List<string>();
            foreach (var (e, c) in creadas)
            {
                var method = c.Props["method"]?.GetValue<string>();
                var r = await duplicados.Handle(deploy.Id, c.Tipo, c.Nombre, c.ParentId, method, ct);
                if (!r.IsSuccess) continue;
                var otros = r.Value!.Where(x => x.ProyectoDueno.Id != deploy.ProyectoId).Select(x => x.ProyectoDueno.Nombre).Distinct().ToList();
                if (otros.Count > 0)
                    avisos.Add($"'{(c.Tipo == "endpoint" ? $"{(method ?? "GET").ToUpperInvariant()} {c.Nombre}" : c.Nombre)}' ya existe en {string.Join(", ", otros)}: ¿debió referenciarse por piezaId?");
            }
            return Result<ResultadoCarga>.Success(new(creados, actualizados, sinCambios, relCreadas, noIncluidos, avisos));
        }

        private Result<ResultadoCarga> Descartar(List<string> errores)
        {
            db.ChangeTracker.Clear();
            return Rechazo(errores);
        }

        private static Result<ResultadoCarga> Rechazo(List<string> errores) =>
            Result<ResultadoCarga>.Failure("El lote tiene errores; no se aplicó nada.", errores.ToArray());

        /// Los padres antes que los hijos.
        private static List<ElementoLote> Ordenar(IReadOnlyList<ElementoLote> l)
        {
            var porClave = l.ToDictionary(e => e.Clave);
            int Profundidad(ElementoLote e) { var n = 0; for (var x = e; x.Padre is { } p; x = porClave[p]) n++; return n; }
            return l.OrderBy(Profundidad).ToList();
        }

        private List<string> Validar(LoteCarga lote, Dictionary<Guid, Componente> vigentes)
        {
            var errores = new List<string>();
            if (lote.Componentes.Count > Maximo) { errores.Add($"Un lote admite como máximo {Maximo} elementos."); return errores; }
            if (lote.Orden is not (null or "columnas" or "cebolla")) errores.Add("orden debe ser \"columnas\" o \"cebolla\".");

            var porClave = new Dictionary<string, ElementoLote>();
            foreach (var e in lote.Componentes)
            {
                if (string.IsNullOrWhiteSpace(e.Clave)) errores.Add("Hay un elemento sin clave.");
                else if (!porClave.TryAdd(e.Clave, e)) errores.Add($"[{e.Clave}] La clave está repetida.");
            }

            string? TipoDe(ElementoLote e) => e.PiezaId is { } p ? vigentes.GetValueOrDefault(p)?.Tipo : e.Tipo;
            foreach (var e in lote.Componentes)
            {
                void Err(string m) => errores.Add($"[{e.Clave}] {m}");
                if (e.PiezaId is { } pid)
                {
                    if (!vigentes.ContainsKey(pid)) Err("La pieza no existe o está retirada.");
                    if (e.Padre is not null) Err("Un elemento con piezaId no lleva padre.");
                }
                else
                {
                    if (!cat.Existe(e.Tipo)) { Err($"El tipo '{e.Tipo}' no existe en el catálogo."); }
                    if (string.IsNullOrWhiteSpace(e.Nombre)) Err("Falta el nombre.");
                    if (e.Padre is null)
                    {
                        if (cat.Existe(e.Tipo) && !cat.HijosPermitidos(null).Contains(e.Tipo)) Err($"Un {e.Tipo} no puede ir en el lienzo de arquitectura.");
                    }
                    else if (!porClave.TryGetValue(e.Padre, out var padre)) Err($"El padre '{e.Padre}' no está en el lote.");
                    else if (EnCiclo(e, porClave)) Err("El padre forma un ciclo.");
                    else if (TipoDe(padre) is { } tp && cat.Existe(e.Tipo) && !cat.HijosPermitidos(tp).Contains(e.Tipo)) Err($"Un {e.Tipo} no puede ir dentro de {tp}.");
                }
                if (Credencial(e.Props) is { } k) Err($"No se guardan credenciales: quita '{k}'.");
            }

            foreach (var r in lote.Relaciones)
            {
                var id = $"{r.Origen} → {r.Destino}";
                if (!porClave.ContainsKey(r.Origen)) errores.Add($"[{id}] El origen '{r.Origen}' no está en el lote.");
                if (!porClave.ContainsKey(r.Destino)) errores.Add($"[{id}] El destino '{r.Destino}' no está en el lote.");
                if (Credencial(r.Props) is { } k) errores.Add($"[{id}] No se guardan credenciales: quita '{k}'.");
            }
            return errores;
        }

        private static bool EnCiclo(ElementoLote e, Dictionary<string, ElementoLote> porClave)
        {
            var vistos = new HashSet<string> { e.Clave };
            for (var x = e; x.Padre is { } p && porClave.TryGetValue(p, out var y); x = y)
                if (!vistos.Add(y.Clave)) return true;
            return false;
        }

        /// Primera clave con aspecto de credencial, en cualquier nivel.
        private static string? Credencial(JsonNode? n) => n switch
        {
            JsonObject o => o.Select(kv => Prohibidas.Any(p => kv.Key.Contains(p, StringComparison.OrdinalIgnoreCase)) ? kv.Key : Credencial(kv.Value)).FirstOrDefault(k => k is not null),
            JsonArray a => a.Select(Credencial).FirstOrDefault(k => k is not null),
            _ => null,
        };

        /// Las claves del lote pisan las existentes; true si algo cambió.
        private static bool Fusionar(JsonObject destino, JsonObject lote)
        {
            var cambio = false;
            foreach (var (k, v) in lote.ToList())
            {
                if (JsonNode.DeepEquals(destino[k], v)) continue;
                destino[k] = v?.DeepClone();
                cambio = true;
            }
            return cambio;
        }
    }
}
