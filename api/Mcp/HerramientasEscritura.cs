using System.ComponentModel;
using ArqApp.Datos;
using ArqApp.Negocio.Carga;
using ArqApp.Negocio.Disenos;
using ArqApp.Negocio.Proyectos;
using ModelContextProtocol.Server;

namespace ArqApp.Mcp;

[McpServerToolType]
public sealed class HerramientasEscritura(IHttpContextAccessor http, CrearProyecto.Handler proyectos, CrearDiseno.Handler disenos, CargarLote.Handler lote)
{
    [McpServerTool(Name = "crear_proyecto"), Description("Crea un proyecto (sistema) con su primer diseño. Exige rol JP, Dev, Arquitecto o Administrador; quien lo crea queda como miembro.")]
    public async Task<string> CrearProyecto([Description("Nombre del sistema")] string nombre, [Description("\"AsIs\" si el sistema ya existe, \"Nuevo\" si se diseña desde cero")] string origen,
        [Description("Descripción opcional")] string? descripcion = null, CancellationToken ct = default)
    {
        Herramienta.ExigirEditor(http);
        if (!Enum.TryParse<OrigenProyecto>(origen, true, out var o)) throw new ModelContextProtocol.McpException("El origen debe ser \"AsIs\" o \"Nuevo\".");
        return Herramienta.Texto(await proyectos.Handle(new(nombre, descripcion, o), ct));
    }

    [McpServerTool(Name = "crear_diseno"), Description("Crea un diseño nuevo (un sprint) en un proyecto, copiando el mapa vigente. Exige rol JP o Dev miembro del proyecto (o Administrador y Arquitecto).")]
    public async Task<string> CrearDiseno([Description("Id del proyecto")] Guid proyectoId, [Description("Nombre del diseño")] string nombre, CancellationToken ct = default)
    {
        Herramienta.ExigirEditor(http);
        return Herramienta.Texto(await disenos.Handle(proyectoId, new(nombre), ct));
    }

    [McpServerTool(Name = "cargar_lote"), Description("Carga de una vez componentes y relaciones en un diseño. Valida todo antes de escribir: si algo falla no se aplica nada y se listan los errores. Es idempotente: repetirlo no duplica. Los elementos se identifican por clave; padre es la clave de otro elemento; piezaId referencia una pieza existente del catálogo. Nunca incluyas credenciales en props. Exige rol JP o Dev miembro del proyecto (o Administrador y Arquitecto).")]
    public async Task<string> CargarLote([Description("Id del diseño")] Guid deployId,
        [Description("Componentes: {clave, tipo, nombre, padre?, piezaId?, descripcion?, props?}")] List<ElementoLote> componentes,
        [Description("Relaciones: {origen, destino, tipo?, orden?, props?} con claves de componentes")] List<RelacionLote>? relaciones = null,
        [Description("Orden del lienzo en la carga inicial: \"columnas\" (por defecto) o \"cebolla\"")] string? orden = null, CancellationToken ct = default)
    {
        Herramienta.ExigirEditor(http);
        return Herramienta.Texto(await lote.Handle(new(deployId, componentes, relaciones ?? [], orden), ct));
    }
}
