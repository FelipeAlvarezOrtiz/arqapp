using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Coordinacion;

public static class CoordinacionEndpoints
{
    public static void MapCoordinacion(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api");

        g.MapGet("/deploys/{id:guid}/disputas", async (Guid id, ObtenerDisputas.Handler h, CancellationToken ct) =>
                (await h.Handle(id, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<ObtenerDisputas.Disputa>>().ProducesProblem(404);
    }
}
