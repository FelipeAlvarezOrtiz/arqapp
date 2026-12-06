using System.Text;
using System.Text.RegularExpressions;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ArqApp.Negocio.Wiki;

/// Crea la página (sin versión base) o le agrega una versión. Restaurar es guardar el contenido de una versión anterior.
public sealed partial class GuardarPagina
{
    public const int MaxBytes = 256 * 1024;

    public sealed record GuardarPaginaCommand(string Contenido, int? VersionBase);
    public sealed record GuardarPaginaResponse(string Slug, int Version);

    [GeneratedRegex("^[a-z0-9-]{1,80}$")] public static partial Regex SlugValido();
    [GeneratedRegex(@"^#\s+(.+?)\s*#*\s*$", RegexOptions.Multiline)] private static partial Regex PrimerTitulo();

    /// El título sale del primer "# …" del Markdown: así no hay un campo aparte que se desfase del texto.
    public static string Titulo(string slug, string md) => PrimerTitulo().Match(md) is { Success: true } m ? m.Groups[1].Value[..Math.Min(200, m.Groups[1].Value.Length)] : slug;

    public sealed class Handler(AppDbContext db, TimeProvider reloj)
    {
        public async Task<Result<GuardarPaginaResponse>> Handle(string slug, GuardarPaginaCommand c, CancellationToken ct)
        {
            if (!SlugValido().IsMatch(slug)) return Result<GuardarPaginaResponse>.Failure("El slug solo admite minúsculas, números y guiones.");
            if (string.IsNullOrWhiteSpace(c.Contenido)) return Result<GuardarPaginaResponse>.Failure("La página no puede quedar vacía.");
            if (Encoding.UTF8.GetByteCount(c.Contenido) > MaxBytes) return Result<GuardarPaginaResponse>.Failure($"La página supera el máximo de {MaxBytes / 1024} KB.");

            var p = await db.PaginasWiki.SingleOrDefaultAsync(x => x.Slug == slug, ct);
            if (p is null)
            {
                if (c.VersionBase is not null) return Result<GuardarPaginaResponse>.NotFound("La página ya no existe.");
                var orden = await db.PaginasWiki.MaxAsync(x => (int?)x.Orden, ct) ?? 0;
                p = new PaginaWiki { Id = Guid.NewGuid(), Slug = slug, Orden = orden + 1 };
                db.Add(p);
            }
            else if (c.VersionBase != p.Vigente)
                return Result<GuardarPaginaResponse>.Conflict($"Alguien guardó la versión {p.Vigente} mientras editabas. Copia tus cambios y recarga.", new { vigente = p.Vigente });

            p.Vigente++;
            p.Titulo = Titulo(slug, c.Contenido);
            db.Add(new PaginaWikiVersion { Id = Guid.NewGuid(), PaginaId = p.Id, Numero = p.Vigente, Contenido = c.Contenido, CreadoEn = reloj.GetUtcNow() });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return Result<GuardarPaginaResponse>.Conflict("Alguien guardó esta página al mismo tiempo. Copia tus cambios y recarga.");
            }
            return Result<GuardarPaginaResponse>.Success(new(slug, p.Vigente));
        }
    }
}
