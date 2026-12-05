using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using ArqApp.Catalogo;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Paquete;

public sealed record PaqueteGenerado(string NombreArchivo, byte[] Zip);

/// Zip con la especificación que una IA implementa. Se arma en memoria desde las filas del diseño; nada se guarda.
public sealed partial class GenerarPaquete
{
    private static readonly Dictionary<EstadoDeploy, string> Estados = new()
    {
        [EstadoDeploy.Borrador] = "Borrador", [EstadoDeploy.EnRevision] = "En revisión", [EstadoDeploy.Aprobado] = "Aprobado",
        [EstadoDeploy.EnImplementacion] = "En implementación", [EstadoDeploy.Desplegado] = "Desplegado",
    };

    public sealed class Handler(AppDbContext db, CatalogoTipos cat)
    {
        public async Task<Result<PaqueteGenerado>> Handle(Guid deployId, CancellationToken ct)
        {
            var d = await db.Deploys.AsNoTracking().FirstOrDefaultAsync(x => x.Id == deployId, ct);
            if (d is null) return Result<PaqueteGenerado>.NotFound("El diseño no existe.");
            if (d.Estado is EstadoDeploy.Borrador or EstadoDeploy.EnRevision)
                return Result<PaqueteGenerado>.Conflict("Aprueba el diseño para generar el paquete.");

            var proyecto = await db.Proyectos.AsNoTracking().Where(p => p.Id == d.ProyectoId).Select(p => p.Nombre).SingleAsync(ct);
            var comps = await db.Componentes.AsNoTracking().Where(c => c.DeployId == deployId).ToListAsync(ct);
            var rels = await db.Relaciones.AsNoTracking().Where(r => r.DeployId == deployId).ToListAsync(ct);
            var duenos = await (from pz in db.Piezas.AsNoTracking()
                                join p in db.Proyectos.AsNoTracking() on pz.ProyectoDuenoId equals p.Id
                                where db.Componentes.Any(c => c.DeployId == deployId && c.PiezaId == pz.Id)
                                select new { pz.Id, ProyectoId = p.Id, p.Nombre }).ToDictionaryAsync(x => x.Id, x => (x.ProyectoId, x.Nombre), ct);
            var baseIds = comps.Where(c => c.BaseId is not null).Select(c => c.BaseId!.Value).ToList();
            var bases = await db.Componentes.AsNoTracking().Where(c => baseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);

            var m = new Modelo(d, proyecto, d.ProyectoId, comps, rels, duenos, bases, cat);
            var raiz = d.Codigo is { Length: > 0 } cod && CodigoSeguro().Replace(cod, "-").Trim('-') is { Length: > 0 } c ? c : $"diseno-{d.Id}";
            return Result<PaqueteGenerado>.Success(new($"{raiz}.zip", Zip(raiz, Entradas(m), FechaFija(d))));
        }
    }

    /// Ruta relativa a la raíz del zip → contenido.
    public static SortedDictionary<string, string> Entradas(Modelo m)
    {
        var e = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var usadas = new HashSet<string>();
        var carpetas = new List<(Componente C, string Carpeta)>();
        foreach (var c in m.Hijos(null).Where(m.Tocado))
        {
            var nombre = Carpeta(c.Nombre, c.Tipo);
            for (var i = 2; !usadas.Add(nombre); i++) nombre = $"{Carpeta(c.Nombre, c.Tipo)}-{i}";
            carpetas.Add((c, nombre));
        }

        foreach (var (c, carpeta) in carpetas)
        {
            var hijos = m.Hijos(c.Id).ToList();
            var contrato = c.Tipo == "api" && c.EstadoCambio != EstadoCambio.Baja && hijos.Any(h => h.Tipo == "endpoint" && h.EstadoCambio != EstadoCambio.Baja);
            var ddl = c.Tipo == "db" ? Tareas.DdlSql(m, c) : null;
            if (contrato) e[$"{carpeta}/openapi.yaml"] = ContratoOpenApi.Yaml(ContratoOpenApi.Api(c, hijos, m.Rels));
            if (ddl is not null) e[$"{carpeta}/ddl.sql"] = ddl;
            e[$"{carpeta}/tasks.md"] = Tareas.Markdown(m, c, contrato, ddl is not null);
        }
        e["README.md"] = Readme(m, carpetas);
        return e;
    }

    private static string Readme(Modelo m, List<(Componente C, string Carpeta)> carpetas)
    {
        var d = m.D;
        var sb = new StringBuilder();
        sb.Append($"# {(d.Codigo is null ? "" : d.Codigo + " · ")}{d.Nombre}\n\n");
        sb.Append($"**Sistema:** {m.Proyecto} · **Estado:** {Estados[d.Estado]} · **Fecha:** {d.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\n\n");
        if (!string.IsNullOrWhiteSpace(d.Objetivo)) sb.Append($"## Objetivo\n\n{d.Objetivo.Trim()}\n\n");
        if (carpetas.Count == 0) return sb.Append("Este diseño no tiene cambios.\n").ToString();

        sb.Append("## Cambios\n\n| Sistema | Contenedor | Tipo | Crear | Modificar | Eliminar | Carpeta |\n|---|---|---|---|---|---|---|\n");
        foreach (var (c, carpeta) in carpetas.OrderBy(x => m.Dueno(x.C), StringComparer.Ordinal).ThenBy(x => x.Carpeta, StringComparer.Ordinal))
        {
            var cambios = m.Subarbol(c.Id).Prepend(c).Where(m.ConCambio).ToList();
            int Cuenta(EstadoCambio e) => cambios.Count(x => Tareas.Accion(x.EstadoCambio) == Tareas.Accion(e));
            sb.Append($"| {m.Dueno(c)} | {Celda(c.Nombre)} | {m.Cat.Etiqueta(c.Tipo)} | {Cuenta(EstadoCambio.Nuevo)} | {Cuenta(EstadoCambio.Modificado)} | {Cuenta(EstadoCambio.Baja)} | `{carpeta}/` |\n");
        }

        sb.Append("\n## Diagrama\n\nLos contenedores que cambian y sus vecinos directos.\n\n```mermaid\n").Append(Mermaid(m, carpetas.Select(x => x.C).ToList())).Append("```\n\n");
        sb.Append("""
            ## Instrucciones para la IA

            1. Implementa por carpeta: cada carpeta es un repositorio (su URL está al inicio de su `tasks.md`) y su `tasks.md` es el trabajo, en orden.
            2. Respeta `openapi.yaml` al pie de la letra: rutas, métodos, parámetros y esquemas. No agregues endpoints que no estén ahí.
            3. Los campos nuevos en un DTO de otro sistema van opcionales y nullables, para no romper a quien ya lo consume.
            4. En `ddl.sql`, las tablas modificadas traen el DDL completo solo como referencia (comentado): escribe el `ALTER`, nunca corras el `CREATE`.
            5. Lo que no está en el paquete no se cambia. Si algo falta o se contradice, pregunta antes de inventarlo.
            6. Cierra cada carpeta revisando sus criterios de aceptación.

            """);
        return sb.ToString();
    }

    private static string Mermaid(Modelo m, List<Componente> tocados)
    {
        var sb = new StringBuilder("flowchart LR\n");
        var ids = tocados.ToDictionary(c => c.Id, c => c);
        var tocadoIds = ids.Keys.ToHashSet();
        var aristas = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var r in m.Rels)
        {
            var a = m.Raiz(m.PorId[r.OrigenId]);
            var b = m.Raiz(m.PorId[r.DestinoId]);
            if (a.Id == b.Id || !(tocadoIds.Contains(a.Id) || tocadoIds.Contains(b.Id))) continue;
            ids.TryAdd(a.Id, a);
            ids.TryAdd(b.Id, b);
            var flecha = r.Tipo is "publica" or "consume" or "correo" ? "-.->" : "-->";
            aristas.Add($"  {Nodo(a)} {flecha}|{r.Tipo}{(r.EstadoCambio == EstadoCambio.Baja ? " (baja)" : "")}| {Nodo(b)}\n");
        }
        var nodos = ids.Values.OrderBy(c => c.Nombre, StringComparer.Ordinal).ThenBy(c => c.Id).ToList();
        foreach (var c in nodos) sb.Append($"  {Nodo(c)}[\"{c.Nombre.Replace("\"", "#quot;")}<br/><small>{m.Cat.Etiqueta(c.Tipo)} · {m.Dueno(c)}</small>\"]\n");
        foreach (var a in aristas) sb.Append(a);
        sb.Append("  classDef nuevo stroke:#16a34a,stroke-width:2px,stroke-dasharray:5 3\n  classDef modificado stroke:#d97706,stroke-width:2px\n  classDef baja stroke:#dc2626,stroke-width:2px,color:#dc2626\n");
        foreach (var c in nodos)
        {
            var clase = c.EstadoCambio switch
            {
                EstadoCambio.Nuevo => "nuevo", EstadoCambio.Baja => "baja",
                _ when tocadoIds.Contains(c.Id) => "modificado", _ => null,
            };
            if (clase is not null) sb.Append($"  class {Nodo(c)} {clase}\n");
        }
        return sb.ToString();
    }

    private static string Nodo(Componente c) => "n" + c.PiezaId.ToString("N")[..12];

    private static string Celda(string s) => s.Replace("|", "\\|");

    /// Nombre de carpeta seguro: solo [a-z0-9-], sin separadores ni "..".
    public static string Carpeta(string nombre, string porDefecto)
    {
        var sinTildes = new string(nombre.Normalize(NormalizationForm.FormD).Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark).ToArray());
        var s = NoPermitido().Replace(sinTildes.ToLowerInvariant(), "-").Trim('-');
        return s.Length > 0 ? s : porDefecto;
    }

    /// Fecha de las entradas: la del despliegue o la del diseño, para que el zip sea determinista.
    private static DateTimeOffset FechaFija(Deploy d) =>
        d.DesplegadoEn ?? new DateTimeOffset(d.Fecha.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private static byte[] Zip(string raiz, SortedDictionary<string, string> entradas, DateTimeOffset fecha)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (ruta, contenido) in entradas)
            {
                var entrada = zip.CreateEntry($"{raiz}/{ruta}", CompressionLevel.Optimal);
                entrada.LastWriteTime = fecha;
                using var w = new StreamWriter(entrada.Open(), new UTF8Encoding(false));
                w.Write(contenido);
            }
        return ms.ToArray();
    }

    [GeneratedRegex("[^a-z0-9]+")] private static partial Regex NoPermitido();
    [GeneratedRegex("[^A-Za-z0-9-]+")] private static partial Regex CodigoSeguro();
}
