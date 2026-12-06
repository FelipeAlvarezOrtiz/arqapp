using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Wiki;

public sealed record VersionWiki(int Numero, string? Autor, DateTimeOffset Fecha);

public sealed class ListarVersiones
{
    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<IReadOnlyList<VersionWiki>>> Handle(string slug, CancellationToken ct)
        {
            var p = await db.PaginasWiki.AsNoTracking().SingleOrDefaultAsync(x => x.Slug == slug, ct);
            if (p is null) return Result<IReadOnlyList<VersionWiki>>.NotFound("No existe esa página.");
            return Result<IReadOnlyList<VersionWiki>>.Success(await (
                from x in db.VersionesWiki.AsNoTracking()
                where x.PaginaId == p.Id
                join u in db.Users.AsNoTracking() on x.CreadoPor equals (Guid?)u.Id into us
                from u in us.DefaultIfEmpty()
                orderby x.Numero descending
                select new VersionWiki(x.Numero, u == null ? null : u.Nombre, x.CreadoEn)).ToListAsync(ct));
        }
    }
}
