using ArqApp.Auth;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Disenos;

public static class DisenosEndpoints
{
    public static void MapDisenos(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api");

        g.MapPost("/proyectos/{id:guid}/disenos", async (Guid id, CrearDiseno.CrearDisenoCommand c, CrearDiseno.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp(r => TypedResults.Created($"/api/deploys/{r.DisenoId}", r)))
            .RequireAuthorization(Politicas.Editar)
            .Produces<CrearDiseno.CrearDisenoResponse>(201).ProducesProblem(404);

        g.MapGet("/deploys/{id:guid}", async (Guid id, ObtenerDiseno.Handler h, CancellationToken ct) =>
                (await h.Handle(id, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<DisenoDetalle>().ProducesProblem(404);

        g.MapPatch("/deploys/{id:guid}", async (Guid id, ActualizarDatosDiseno.ActualizarDatosDisenoCommand c, ActualizarDatosDiseno.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp())
            .RequireAuthorization(Politicas.Editar)
            .Produces(204).ProducesProblem(404).ProducesProblem(409);
    }
}
