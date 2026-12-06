using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Wiki;

public sealed record PaginaResumen(string Slug, string Titulo, int Vigente);

public sealed class ListarPaginas
{
    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<IReadOnlyList<PaginaResumen>>> Handle(CancellationToken ct) =>
            Result<IReadOnlyList<PaginaResumen>>.Success(await db.PaginasWiki.AsNoTracking().OrderBy(p => p.Orden).ThenBy(p => p.Slug)
                .Select(p => new PaginaResumen(p.Slug, p.Titulo, p.Vigente)).ToListAsync(ct));
    }
}
