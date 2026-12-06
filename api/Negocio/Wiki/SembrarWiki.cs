using System.Text.RegularExpressions;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Wiki;

/// Carga docs/wiki/*.md (copiados a la salida como wiki/) si la wiki está vacía. Corre en todo ambiente: es contenido, no demo.
/// "01-que-es.md" → slug "que-es", orden por nombre de archivo. Después se mantiene desde la app.
public sealed partial class SembrarWiki
{
    [GeneratedRegex(@"^\d+-")] private static partial Regex Prefijo();

    public sealed class Handler(AppDbContext db, TimeProvider reloj)
    {
        public async Task<Result<Unit>> Handle(string carpeta, CancellationToken ct)
        {
            if (!Directory.Exists(carpeta) || await db.PaginasWiki.AnyAsync(ct)) return Result<Unit>.Success(Unit.Value);
            var orden = 0;
            foreach (var archivo in Directory.GetFiles(carpeta, "*.md").Order(StringComparer.Ordinal))
            {
                var slug = Prefijo().Replace(Path.GetFileNameWithoutExtension(archivo), "");
                if (!GuardarPagina.SlugValido().IsMatch(slug)) return Result<Unit>.Failure($"docs/wiki/{Path.GetFileName(archivo)}: el nombre no sirve de slug.");
                var md = await File.ReadAllTextAsync(archivo, ct);
                var p = new PaginaWiki { Id = Guid.NewGuid(), Slug = slug, Titulo = GuardarPagina.Titulo(slug, md), Orden = ++orden, Vigente = 1 };
                db.Add(p);
                db.Add(new PaginaWikiVersion { Id = Guid.NewGuid(), PaginaId = p.Id, Numero = 1, Contenido = md, CreadoEn = reloj.GetUtcNow() });
            }
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
