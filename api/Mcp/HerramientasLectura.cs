using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArqApp.Auth;
using ArqApp.Catalogo;
using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Negocio.Comun;
using ArqApp.Negocio.Disenos;
using ArqApp.Negocio.Proyectos;
using ArqApp.Negocio.Wiki;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ArqApp.Mcp;

/// Utilidades de las herramientas: Result → texto JSON o error MCP en español.
public static class Herramienta
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() }, WriteIndented = false };

    public static string Texto<T>(Result<T> r)
    {
        if (r.IsSuccess) return JsonSerializer.Serialize(r.Value, Opciones);
        var detalle = r.Detalle is null ? "" : "\n" + JsonSerializer.Serialize(r.Detalle, Opciones);
        throw new McpException(r.Error + detalle);
    }

    public static void ExigirEditor(IHttpContextAccessor http)
    {
        var u = http.HttpContext?.User;
        // Primera puerta, por rol; la pertenencia al proyecto la revisa cada caso de uso (Acceso).
        if (u is null || !(u.IsInRole(Roles.Administrador) || u.IsInRole(Roles.Arquitecto) || u.IsInRole(Roles.JP) || u.IsInRole(Roles.Dev)))
            throw new McpException("Tu rol no permite editar.");
    }
}

[McpServerToolType]
public sealed class HerramientasLectura(CatalogoTipos catalogo, ListarProyectos.Handler proyectos, ObtenerDiseno.Handler diseno, BuscarPiezas.Handler piezas,
    ListarPaginas.Handler paginas, ObtenerPagina.Handler pagina)
{
    [McpServerTool(Name = "catalogo_tipos"), Description("Devuelve el catálogo de tipos (tipos.json): tipos, campos, obligatorios y qué puede ir dentro de qué. Úsalo para mapear lo que encuentres en el código.")]
    public string CatalogoTipos() => catalogo.Json;

    [McpServerTool(Name = "listar_proyectos"), Description("Lista los proyectos (sistemas) con su DEPLOY vigente y sus diseños abiertos.")]
    public async Task<string> ListarProyectos(CancellationToken ct = default) =>
        Herramienta.Texto(await proyectos.Handle(new Negocio.Proyectos.ListarProyectos.ListarProyectosQuery(), ct));

    [McpServerTool(Name = "listar_componentes"), Description("Componentes (con su ruta) y relaciones de un diseño.")]
    public async Task<string> ListarComponentes([Description("Id del diseño")] Guid deployId, CancellationToken ct = default)
    {
        var r = await diseno.Handle(deployId, ct);
        if (!r.IsSuccess) return Herramienta.Texto(r);
        var d = r.Value!;
        var porId = d.Componentes.ToDictionary(c => c.Id);
        string Ruta(ComponenteDto c) => string.Join(" › ", Cadena(c).Reverse().Select(x => x.Nombre));
        IEnumerable<ComponenteDto> Cadena(ComponenteDto c)
        {
            for (ComponenteDto? x = c; x is not null; x = x.ParentId is { } p && porId.TryGetValue(p, out var y) ? y : null) yield return x;
        }
        return Herramienta.Texto(Result<object>.Success(new
        {
            deploy = d.Deploy,
            componentes = d.Componentes.Select(c => new { c.Id, c.PiezaId, c.Tipo, c.Nombre, ruta = Ruta(c), c.EstadoCambio, c.Props }),
            relaciones = d.Relaciones.Select(x => new { x.OrigenId, x.DestinoId, x.Tipo, x.Orden }),
        }));
    }

    [McpServerTool(Name = "buscar_catalogo"), Description("Busca piezas en el catálogo global (todos los sistemas). Úsalo antes de crear una pieza que podría pertenecer a otro sistema.")]
    public async Task<string> BuscarCatalogo([Description("Texto a buscar en nombre o descripción")] string texto, [Description("Tipo opcional")] string? tipo = null, CancellationToken ct = default) =>
        Herramienta.Texto(await piezas.Handle(texto, tipo, ct));

    [McpServerTool(Name = "listar_wiki"), Description("Lista las páginas de la wiki de la app (slug y título): qué es la app, cómo se usa, glosario, roles, conexión por MCP y sugerencias de arquitectura de Andina.")]
    public async Task<string> ListarWiki(CancellationToken ct = default) => Herramienta.Texto(await paginas.Handle(ct));

    [McpServerTool(Name = "leer_wiki"), Description("Devuelve el Markdown vigente de una página de la wiki. Úsalo para responder con el texto oficial qué significa un término o qué patrón recomienda Andina.")]
    public async Task<string> LeerWiki([Description("Slug de la página, de listar_wiki")] string slug, CancellationToken ct = default)
    {
        var r = await pagina.Handle(slug, null, ct);
        return r.IsSuccess ? r.Value!.Contenido : Herramienta.Texto(r);
    }
}
