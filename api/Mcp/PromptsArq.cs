using System.ComponentModel;
using ModelContextProtocol.Server;

namespace ArqApp.Mcp;

[McpServerPromptType]
public sealed class PromptsArq
{
    [McpServerPrompt(Name = "cargar-asis"), Description("Receta para cargar el as-is de un sistema desde sus repos descargados.")]
    public static string CargarAsis([Description("Nombre del proyecto (sistema)")] string proyecto, [Description("Carpeta con los repos descargados")] string rutaRepos) => $"""
        Carga el as-is del sistema "{proyecto}" leyendo los repos de "{rutaRepos}". Sigue esta receta en orden:

        1. Lee primero el gateway (`ocelot.json`): para cada ruta, upstream → host, puerto y path downstream. El nombre del host suele revelar la API real que hay detrás.
        2. Por cada API: endpoints (controllers y `Map*`), clientes HTTP y sus URL base, cadenas de conexión (nunca credenciales: no las copies ni las pongas en props), `DbContext`, `DbSet` y el SQL de Dapper para los pasos de datos. Registra el uso de Redis o caché (IDistributedCache, StackExchange.Redis, cadenas de conexión sin credenciales) como pieza "cache".
           - Controllers: por cada clase `*Controller` (carpeta `Controllers/`) crea una pieza `controller` hija de la API, con `props.base` = la ruta de su `[Route]`, y una relación controller → endpoint hacia cada endpoint de sus acciones. Pon `props.estilo` = "Controllers" en la API solo si cargas sus controllers; con `Map*` usa "Minimal API".
           - Endpoints: hijos de la API; `nombre` = solo la ruta (por ejemplo `/api/polizas`) y el verbo en `props.method` (GET, POST…), nunca dentro del nombre.
        3. Scripts de BD: tablas, vistas y packages con sus firmas.
        4. Web: rutas y llamadas a APIs.
        5. Antes de crear una pieza que pertenece a otro sistema (por ejemplo, una API a la que se llama vía gateway y cuyo repo no tienes), búscala con `buscar_catalogo` y referénciala por `piezaId`. Si no existe en el catálogo, créala como tipo `externo` e infórmalo.
        6. Consulta `catalogo_tipos` y mapea todo al catálogo. Registra `props.repo` con la salida de `git remote get-url origin` de cada repo. Usa `listar_proyectos` para ver si "{proyecto}" existe; si no, `crear_proyecto` (origen AsIs); si existe y no tiene un diseño abierto, `crear_diseno`.
        7. Envía un solo `cargar_lote` con todos los componentes y relaciones. Si responde con errores, corrígelos y reenvía el lote completo. Si el usuario pidió el orden en cebolla, pasa orden = "cebolla"; si no, omítelo.
        8. Informa al final: `noIncluidos`, `avisos` y todo lo que no pudiste resolver.
        """;
}
