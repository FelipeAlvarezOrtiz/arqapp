using ArqApp.Auth;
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

        g.MapGet("/deploys/{id:guid}/actualizacion", async (Guid id, ObtenerPlanActualizacion.Handler h, CancellationToken ct) =>
                (await h.Handle(id, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<PlanActualizacion>().ProducesProblem(404);

        g.MapPost("/deploys/{id:guid}/actualizar", async (Guid id, ActualizarDiseno.ActualizarDisenoCommand c, ActualizarDiseno.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp())
            .RequireAuthorization(Politicas.Editar)
            .Produces(204).ProducesProblem(400).ProducesProblem(404).Produces<ProblemaActualizacion>(409, "application/problem+json");
    }
}
