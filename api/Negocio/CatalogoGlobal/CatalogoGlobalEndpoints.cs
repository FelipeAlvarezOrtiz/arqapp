using ArqApp.Auth;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.CatalogoGlobal;

public static class CatalogoGlobalEndpoints
{
    public static void MapCatalogoGlobal(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api");

        g.MapGet("/catalogo/piezas", async (string? texto, string? tipo, BuscarPiezas.Handler h, CancellationToken ct) =>
                (await h.Handle(texto, tipo, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<PiezaCatalogo>>();

        g.MapGet("/deploys/{id:guid}/duplicados", async (Guid id, string tipo, string nombre, Guid? parentId, string? method, BuscarDuplicados.Handler h, CancellationToken ct) =>
                (await h.Handle(id, tipo, nombre, parentId, method, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<PiezaCatalogo>>().ProducesProblem(400).ProducesProblem(404);

        g.MapPost("/deploys/{id:guid}/desde-catalogo", async (Guid id, AgregarDesdeCatalogo.AgregarDesdeCatalogoCommand c, AgregarDesdeCatalogo.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp(r => TypedResults.Created($"/api/componentes/{r.ComponenteId}", r)))
            .RequireAuthorization(Politicas.Editar)
            .Produces<AgregarDesdeCatalogo.AgregarDesdeCatalogoResponse>(201).ProducesProblem(404).ProducesProblem(409);
    }
}
