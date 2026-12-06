using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Wiki;

/// Autor null: la cargó la semilla desde docs/wiki.
public sealed record PaginaDto(string Slug, string Titulo, int Version, int Vigente, string Contenido, string? Autor, DateTimeOffset Fecha);

public sealed class ObtenerPagina
{
    public sealed class Handler(AppDbContext db)
    {
        /// Sin versión, la vigente.
        public async Task<Result<PaginaDto>> Handle(string slug, int? version, CancellationToken ct)
        {
            var p = await db.PaginasWiki.AsNoTracking().SingleOrDefaultAsync(x => x.Slug == slug, ct);
            if (p is null) return Result<PaginaDto>.NotFound("No existe esa página.");
            var n = version ?? p.Vigente;
            var v = await (from x in db.VersionesWiki.AsNoTracking()
                           where x.PaginaId == p.Id && x.Numero == n
                           join u in db.Users.AsNoTracking() on x.CreadoPor equals (Guid?)u.Id into us
                           from u in us.DefaultIfEmpty()
                           select new { x.Contenido, Autor = u == null ? null : u.Nombre, x.CreadoEn }).SingleOrDefaultAsync(ct);
            return v is null
                ? Result<PaginaDto>.NotFound($"La página no tiene la versión {n}.")
                : Result<PaginaDto>.Success(new(p.Slug, p.Titulo, n, p.Vigente, v.Contenido, v.Autor, v.CreadoEn));
        }
    }
}
