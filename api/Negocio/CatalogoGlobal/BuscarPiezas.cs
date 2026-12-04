using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.CatalogoGlobal;

public sealed class BuscarPiezas
{
    public sealed class Handler(Candidatas candidatas)
    {
        public async Task<Result<IReadOnlyList<PiezaCatalogo>>> Handle(string? texto, string? tipo, CancellationToken ct)
        {
            var t = string.IsNullOrWhiteSpace(texto) ? null : Normalizar.Nombre("", texto, []);
            var lista = (await candidatas.ListarAsync(string.IsNullOrWhiteSpace(tipo) ? null : tipo, ct))
                .Where(x => t is null || Normalizar.Nombre("", x.C.Nombre, []).Contains(t) || (x.C.Descripcion ?? "").ToLowerInvariant().Contains(t))
                .OrderBy(x => x.C.Nombre, StringComparer.OrdinalIgnoreCase).Take(50).ToList();
            return Result<IReadOnlyList<PiezaCatalogo>>.Success(await candidatas.ArmarAsync(lista, ct));
        }
    }
}
