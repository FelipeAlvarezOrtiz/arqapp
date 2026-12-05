using System.ComponentModel;
using ArqApp.Datos;
using ArqApp.Negocio.Disenos;
using ArqApp.Negocio.Proyectos;
using ModelContextProtocol.Server;

namespace ArqApp.Mcp;

[McpServerToolType]
public sealed class HerramientasEscritura(IHttpContextAccessor http, CrearProyecto.Handler proyectos, CrearDiseno.Handler disenos)
{
    [McpServerTool(Name = "crear_proyecto"), Description("Crea un proyecto (sistema) con su primer diseño. Exige rol Editor o Administrador.")]
    public async Task<string> CrearProyecto([Description("Nombre del sistema")] string nombre, [Description("\"AsIs\" si el sistema ya existe, \"Nuevo\" si se diseña desde cero")] string origen,
        [Description("Descripción opcional")] string? descripcion, CancellationToken ct)
    {
        Herramienta.ExigirEditor(http);
        if (!Enum.TryParse<OrigenProyecto>(origen, true, out var o)) throw new ModelContextProtocol.McpException("El origen debe ser \"AsIs\" o \"Nuevo\".");
        return Herramienta.Texto(await proyectos.Handle(new(nombre, descripcion, o), ct));
    }

    [McpServerTool(Name = "crear_diseno"), Description("Crea un diseño nuevo (un sprint) en un proyecto, copiando el mapa vigente. Exige rol Editor o Administrador.")]
    public async Task<string> CrearDiseno([Description("Id del proyecto")] Guid proyectoId, [Description("Nombre del diseño")] string nombre, CancellationToken ct)
    {
        Herramienta.ExigirEditor(http);
        return Herramienta.Texto(await disenos.Handle(proyectoId, new(nombre), ct));
    }
}
