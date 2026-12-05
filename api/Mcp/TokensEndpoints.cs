using System.Security.Claims;
using ArqApp.Datos;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Mcp;

public sealed record NuevoToken(string Nombre, int? Dias);
public sealed record TokenCreado(Guid Id, string Nombre, string Token, DateTimeOffset ExpiraEn);
public sealed record TokenResumen(Guid Id, string Nombre, DateTimeOffset CreadoEn, DateTimeOffset? ExpiraEn, DateTimeOffset? RevocadoEn);

public static class TokensEndpoints
{
    public static void MapTokensMcp(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/tokens-mcp").RequireAuthorization();

        g.MapPost("/", async (NuevoToken n, ClaimsPrincipal p, AppDbContext db, TimeProvider reloj, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(n.Nombre)) return Results.Problem("El token necesita un nombre.", statusCode: 400);
            if (n.Dias is <= 0 or > 365) return Results.Problem("La vigencia debe estar entre 1 y 365 días.", statusCode: 400);
            var token = TokenMcpHash.Generar(out var hash);
            var ahora = reloj.GetUtcNow();
            var t = new TokenMcp
            {
                Id = Guid.NewGuid(), UsuarioId = Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!), Nombre = n.Nombre.Trim(),
                Hash = hash, CreadoEn = ahora, ExpiraEn = ahora.AddDays(n.Dias ?? 90),
            };
            db.TokensMcp.Add(t);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/tokens-mcp/{t.Id}", new TokenCreado(t.Id, t.Nombre, token, t.ExpiraEn!.Value));
        }).Produces<TokenCreado>(201).ProducesProblem(400);

        g.MapGet("/", async (ClaimsPrincipal p, AppDbContext db, CancellationToken ct) =>
        {
            var yo = Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
            return await db.TokensMcp.AsNoTracking().Where(t => t.UsuarioId == yo).OrderByDescending(t => t.CreadoEn)
                .Select(t => new TokenResumen(t.Id, t.Nombre, t.CreadoEn, t.ExpiraEn, t.RevocadoEn)).ToListAsync(ct);
        }).Produces<List<TokenResumen>>();

        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal p, AppDbContext db, TimeProvider reloj, CancellationToken ct) =>
        {
            var yo = Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var t = await db.TokensMcp.FirstOrDefaultAsync(x => x.Id == id && x.UsuarioId == yo, ct);
            if (t is null) return Results.Problem("El token no existe.", statusCode: 404);
            t.RevocadoEn ??= reloj.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).ProducesProblem(404);
    }
}
