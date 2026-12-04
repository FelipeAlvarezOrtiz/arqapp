using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Impacto;

public static class ImpactoEndpoints
{
    public static void MapImpacto(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api");

        g.MapGet("/piezas/{piezaId:guid}/dependientes", async (Guid piezaId, bool? transitivo, Guid? deploy, ObtenerDependientes.Handler h, CancellationToken ct) =>
                (await h.Handle(piezaId, transitivo ?? false, deploy, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<ObtenerDependientes.Dependiente>>().ProducesProblem(404);

        g.MapGet("/catalogo/host/{host}", async (string host, BuscarPorHost.Handler h, CancellationToken ct) =>
                (await h.Handle(host, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<PiezaCatalogo>>();

        g.MapGet("/piezas/{piezaId:guid}/historia", async (Guid piezaId, ObtenerHistoria.Handler h, CancellationToken ct) =>
                (await h.Handle(piezaId, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<ObtenerHistoria.PasoHistoria>>().ProducesProblem(404);
    }
}
