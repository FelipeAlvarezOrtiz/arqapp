using System.Text;
using System.Text.Json.Nodes;
using ArqApp.Catalogo;
using ArqApp.Datos;
using ArqApp.Negocio.Carga;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Paquete;

/// Props que llegan al paquete: todas menos las que parecen credenciales, en orden de clave.
public static class Props
{
    public static IEnumerable<(string Clave, string Valor)> Visibles(JsonObject props) =>
        props.Where(kv => !CargarLote.Prohibidas.Any(p => kv.Key.Contains(p, StringComparison.OrdinalIgnoreCase)))
            .Select(kv => (kv.Key, Valor: kv.Value is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : kv.Value?.ToJsonString() ?? ""))
            .Where(kv => kv.Valor.Length > 0)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal);

    public static string? Texto(JsonObject props, string clave) =>
        Visibles(props).Where(kv => kv.Clave == clave).Select(kv => kv.Valor).FirstOrDefault();
}

/// Las filas del diseño, con los índices que usan el README, las tareas y el DDL.
public sealed class Modelo(Deploy d, string proyecto, Guid proyectoId, List<Componente> comps, List<Relacion> rels,
    Dictionary<Guid, (Guid Id, string Nombre)> duenos, Dictionary<Guid, Componente> bases, CatalogoTipos cat)
{
    public Deploy D => d;
    public string Proyecto => proyecto;
    public List<Componente> Comps => comps;
    public List<Relacion> Rels => rels;
    public CatalogoTipos Cat => cat;
    public Dictionary<Guid, Componente> PorId { get; } = comps.ToDictionary(c => c.Id);
    private readonly ILookup<Guid?, Componente> _hijos = comps.ToLookup(c => c.ParentId);

    /// Orden estable: tipo, nombre, id.
    public IEnumerable<Componente> Hijos(Guid? padre) =>
        _hijos[padre].OrderBy(c => c.Tipo, StringComparer.Ordinal).ThenBy(c => c.Nombre, StringComparer.Ordinal).ThenBy(c => c.Id);

    public IEnumerable<Componente> Subarbol(Guid padre) => Hijos(padre).SelectMany(h => Subarbol(h.Id).Prepend(h));

    public Componente Raiz(Componente c) { while (c.ParentId is { } p) c = PorId[p]; return c; }

    public string Dueno(Componente c) => duenos[c.PiezaId].Nombre;
    public bool Ajena(Componente c) => duenos[c.PiezaId].Id != proyectoId;
    public Componente? Base(Componente c) => c.BaseId is { } b ? bases.GetValueOrDefault(b) : null;

    public IEnumerable<Relacion> Salientes(Componente c) =>
        rels.Where(r => r.OrigenId == c.Id).OrderBy(r => r.Orden ?? int.MaxValue).ThenBy(r => PorId[r.DestinoId].Nombre, StringComparer.Ordinal).ThenBy(r => r.Id);

    /// Cambia la pieza o alguna de sus relaciones salientes.
    public bool ConCambio(Componente c) => c.EstadoCambio != EstadoCambio.Existente || Salientes(c).Any(r => r.EstadoCambio != EstadoCambio.Existente);

    public bool Tocado(Componente raiz) => ConCambio(raiz) || Subarbol(raiz.Id).Any(ConCambio);

    public static string Titulo(Componente c) => c.Tipo == "endpoint" ? $"{(Props.Texto(c.Props, "method") ?? "GET").ToUpperInvariant()} {c.Nombre}" : c.Nombre;
}

public static class Tareas
{
    private static readonly Dictionary<string, string> Verbos = new()
    {
        ["rest"] = "llama a", ["datos"] = "accede a", ["publica"] = "publica en", ["consume"] = "consume de",
        ["correo"] = "envía correo con", ["usa"] = "usa", ["fk"] = "referencia a",
    };

    public static string Accion(EstadoCambio e) => e switch
    {
        EstadoCambio.Nuevo => "Crear", EstadoCambio.Baja => "Eliminar", _ => "Modificar",
    };

    public static string Markdown(Modelo m, Componente cont, bool conContrato, bool conDdl)
    {
        var sb = new StringBuilder();
        sb.Append($"# {cont.Nombre} · tareas\n\n");
        sb.Append($"{m.Cat.Etiqueta(cont.Tipo)} del sistema {m.Dueno(cont)}.");
        if (cont.EstadoCambio != EstadoCambio.Existente) sb.Append($" **{Accion(cont.EstadoCambio)} el contenedor completo.**");
        sb.Append('\n');
        foreach (var (k, v) in Props.Visibles(cont.Props)) sb.Append($"- {k}: {Valor(v)}\n");
        if (conContrato) sb.Append("\nEl contrato está en `openapi.yaml`, junto a este archivo.\n");
        if (conDdl) sb.Append("\nEl DDL está en `ddl.sql`, junto a este archivo.\n");

        var cambios = m.Subarbol(cont.Id).Where(m.ConCambio).ToList();
        var ctrl = Controllers.PorEndpoint(m.Comps, m.Rels);
        var criterios = new List<string>();
        var n = 0;
        foreach (var c in cambios)
        {
            var accion = Accion(c.EstadoCambio);
            sb.Append($"\n## {++n}. {accion} {m.Cat.Etiqueta(c.Tipo).ToLowerInvariant()} `{Modelo.Titulo(c)}`\n\n");
            if (c.ParentId != cont.Id) sb.Append($"Dentro de `{m.PorId[c.ParentId!.Value].Nombre}`.\n\n");
            if (ctrl.TryGetValue(c.Id, out var ct)) sb.Append($"Acción del controller `{ct.Nombre}`{(Props.Texto(ct.Props, "base") is { } b ? $" (ruta base `{b}`)" : "")}.\n\n");
            if (m.Ajena(c)) sb.Append($"> De {m.Dueno(c)}: cambio compatible (opcional y nullable).\n\n");
            if (!string.IsNullOrWhiteSpace(c.Descripcion)) sb.Append($"{c.Descripcion.Trim()}\n\n");
            switch (c.EstadoCambio)
            {
                case EstadoCambio.Nuevo:
                    foreach (var (k, v) in Props.Visibles(c.Props)) sb.Append($"- {k}: {Valor(v)}\n");
                    break;
                case EstadoCambio.Modificado:
                    Diferencias(sb, m.Base(c), c);
                    break;
                case EstadoCambio.Baja:
                    sb.Append("Quitar la pieza y su código. Antes, confirmar que nadie más la usa (Impacto en la app).\n");
                    var usan = m.Rels.Where(r => r.DestinoId == c.Id && r.EstadoCambio != EstadoCambio.Baja).Select(r => m.PorId[r.OrigenId]).ToList();
                    if (usan.Count > 0) sb.Append($"En este diseño aún la usan: {string.Join(", ", usan.Select(u => $"`{Modelo.Titulo(u)}`"))}.\n");
                    break;
            }

            var pasos = c.EstadoCambio == EstadoCambio.Baja ? [] : m.Salientes(c).ToList();
            if (pasos.Count > 0)
            {
                sb.Append("\nPasos, en orden:\n\n");
                var i = 0;
                foreach (var r in pasos)
                {
                    var texto = Paso(m, c, r);
                    sb.Append($"{++i}. {texto}{r.EstadoCambio switch { EstadoCambio.Nuevo => " *(paso nuevo)*", EstadoCambio.Baja => " *(quitar este paso)*", EstadoCambio.Modificado => " *(paso modificado)*", _ => "" }}\n");
                    if (r.EstadoCambio != EstadoCambio.Baja) criterios.Add($"`{Modelo.Titulo(c)}` cumple el paso {i}: {texto}.");
                }
            }

            if (c.Tipo == "endpoint")
                criterios.Insert(criterios.Count - pasos.Count(r => r.EstadoCambio != EstadoCambio.Baja),
                    c.EstadoCambio == EstadoCambio.Baja ? $"`{Modelo.Titulo(c)}` ya no responde (404)." : $"`{Modelo.Titulo(c)}` responde según `openapi.yaml`.");
        }
        if (conDdl) criterios.Add("`ddl.sql` revisado y aplicado en desarrollo; las tablas modificadas, con su ALTER.");

        if (criterios.Count > 0)
        {
            sb.Append("\n## Criterios de aceptación\n\n");
            foreach (var c in criterios) sb.Append($"- [ ] {c}\n");
        }
        return sb.ToString();
    }

    /// "INSERT POLIZA (emision-db) vía EF Core".
    private static string Paso(Modelo m, Componente origen, Relacion r)
    {
        var dest = m.PorId[r.DestinoId];
        var raiz = m.Raiz(dest);
        var verbo = Props.Texto(r.Props, "op") ?? Verbos.GetValueOrDefault(r.Tipo, r.Tipo);
        var donde = raiz.Id == m.Raiz(origen).Id ? "" : $" ({raiz.Nombre})";
        var via = r.Tipo == "datos" && Props.Texto(m.Raiz(origen).Props, "acceso") is { } a ? $" vía {a}" : "";
        var nombre = dest.ParentId is { } p && p != raiz.Id ? $"{m.PorId[p].Nombre}.{Modelo.Titulo(dest)}" : Modelo.Titulo(dest);
        return $"{verbo} {nombre}{donde}{via}";
    }

    private static void Diferencias(StringBuilder sb, Componente? antes, Componente c)
    {
        if (antes is null) { foreach (var (k, v) in Props.Visibles(c.Props)) sb.Append($"- {k}: {Valor(v)}\n"); return; }
        if (antes.Nombre != c.Nombre) sb.Append($"- nombre: `{antes.Nombre}` → `{c.Nombre}`\n");
        var a = Props.Visibles(antes.Props).ToDictionary(kv => kv.Clave, kv => kv.Valor);
        var b = Props.Visibles(c.Props).ToDictionary(kv => kv.Clave, kv => kv.Valor);
        foreach (var k in a.Keys.Union(b.Keys).Order(StringComparer.Ordinal))
        {
            var va = a.GetValueOrDefault(k);
            var vb = b.GetValueOrDefault(k);
            if (va == vb) continue;
            if ((va ?? "").Contains('\n') || (vb ?? "").Contains('\n'))
                sb.Append($"- {k}, antes:\n{Bloque(va ?? "")}  ahora:\n{Bloque(vb ?? "")}");
            else sb.Append($"- {k}: {(va is null ? "*(sin valor)*" : $"`{va}`")} → {(vb is null ? "*(se quita)*" : $"`{vb}`")}\n");
        }
    }

    private static string Valor(string v) => v.Contains('\n') ? "\n" + Bloque(v) : $"`{v}`";

    private static string Bloque(string v) => $"  ```\n{string.Join("\n", v.Split('\n').Select(l => "  " + l.TrimEnd()))}\n  ```\n";

    /// DDL de una BD: CREATE de lo nuevo; lo modificado, comentado como referencia para escribir el ALTER.
    public static string? DdlSql(Modelo m, Componente db)
    {
        var objetos = m.Subarbol(db.Id).Where(c => c.Tipo is "tabla" or "vista" && c.EstadoCambio != EstadoCambio.Existente).ToList();
        if (objetos.Count == 0) return null;
        var sb = new StringBuilder();
        var esquema = Props.Texto(db.Props, "esquema");
        sb.Append($"-- {db.Nombre} · {Props.Texto(db.Props, "motor") ?? "motor sin indicar"}{(esquema is null ? "" : $" · esquema {esquema}")}\n");
        sb.Append($"-- Generado desde {m.D.Codigo ?? m.D.Nombre}. Revisar antes de ejecutar.\n");
        foreach (var o in objetos)
        {
            sb.Append('\n');
            var cols = Props.Texto(o.Props, "columnas") ?? "";
            var create = o.Tipo == "tabla" ? Ddl.Tabla(o.Nombre, cols) : null;
            switch (o.EstadoCambio)
            {
                case EstadoCambio.Nuevo when create is not null:
                    sb.Append($"-- NUEVA: {o.Nombre}\n{create}\n");
                    break;
                case EstadoCambio.Nuevo:
                    sb.Append($"-- VISTA NUEVA: {o.Nombre}: escribir el CREATE VIEW.\n-- origen: {Props.Texto(o.Props, "origen") ?? "(sin indicar)"}\n");
                    foreach (var l in Lineas(cols)) sb.Append($"--   {l}\n");
                    break;
                case EstadoCambio.Modificado:
                    sb.Append($"-- MODIFICADA: {o.Nombre}: escribir el ALTER; DDL completo de referencia:\n");
                    var antes = Lineas(Props.Texto(m.Base(o)?.Props ?? [], "columnas") ?? "").DistinctBy(Clave).ToDictionary(Clave, l => l);
                    var ahora = Lineas(cols).DistinctBy(Clave).ToDictionary(Clave, l => l);
                    foreach (var l in ahora.Where(kv => !antes.ContainsKey(kv.Key))) sb.Append($"-- + columna nueva: {l.Value}\n");
                    foreach (var l in ahora.Where(kv => antes.TryGetValue(kv.Key, out var a) && a != kv.Value)) sb.Append($"-- ~ columna cambiada: {antes[l.Key]} → {l.Value}\n");
                    foreach (var l in antes.Where(kv => !ahora.ContainsKey(kv.Key))) sb.Append($"-- - columna quitada: {l.Value}\n");
                    foreach (var l in (create ?? "").Split('\n').Where(l => l.Length > 0)) sb.Append($"-- {l}\n");
                    break;
                case EstadoCambio.Baja:
                    sb.Append($"-- DADA DE BAJA: {o.Nombre}: escribir el DROP tras confirmar que nadie la usa.\n");
                    break;
            }
        }
        return sb.ToString();
    }

    private static IEnumerable<string> Lineas(string s) => s.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0);

    private static string Clave(string linea) => linea.Split(' ', 2)[0].ToUpperInvariant();
}
