using ArqApp.Auth;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Wiki;

public static class WikiEndpoints
{
    public static void MapWiki(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/wiki");

        g.MapGet("/", async (ListarPaginas.Handler h, CancellationToken ct) => (await h.Handle(ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<PaginaResumen>>();

        g.MapGet("/{slug}", async (string slug, int? version, ObtenerPagina.Handler h, CancellationToken ct) => (await h.Handle(slug, version, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<PaginaDto>().ProducesProblem(404);

        g.MapGet("/{slug}/versiones", async (string slug, ListarVersiones.Handler h, CancellationToken ct) => (await h.Handle(slug, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<VersionWiki>>().ProducesProblem(404);

        g.MapPut("/{slug}", async (string slug, GuardarPagina.GuardarPaginaCommand c, GuardarPagina.Handler h, CancellationToken ct) => (await h.Handle(slug, c, ct)).ToHttp())
            .RequireAuthorization(Politicas.Gobernar)
            .Produces<GuardarPagina.GuardarPaginaResponse>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
    }
}
