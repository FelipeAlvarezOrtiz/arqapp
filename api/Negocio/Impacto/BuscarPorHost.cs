using System.Text.Json.Nodes;
using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Impacto;

public sealed class BuscarPorHost
{
    public sealed class Handler(Vigencia vigencia, Candidatas candidatas)
    {
        public async Task<Result<IReadOnlyList<PiezaCatalogo>>> Handle(string host, CancellationToken ct)
        {
            var h = host.Trim();
            var lista = (await vigencia.VersionesVigentesAsync()).Values
                .Where(c => c.Props["host"] is JsonValue v && v.TryGetValue<string>(out var s) && string.Equals(s.Trim(), h, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.Nombre, StringComparer.OrdinalIgnoreCase).Select(c => (c, "vigente")).ToList();
            return Result<IReadOnlyList<PiezaCatalogo>>.Success(await candidatas.ArmarAsync(lista, ct));
        }
    }
}
