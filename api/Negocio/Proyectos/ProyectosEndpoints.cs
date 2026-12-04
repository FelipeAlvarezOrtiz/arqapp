using ArqApp.Auth;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Proyectos;

public static class ProyectosEndpoints
{
    public static void MapProyectos(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/proyectos");

        g.MapPost("/", async (CrearProyecto.CrearProyectoCommand c, CrearProyecto.Handler h, CancellationToken ct) =>
                (await h.Handle(c, ct)).ToHttp(r => TypedResults.Created($"/api/deploys/{r.DisenoId}", r)))
            .RequireAuthorization(Politicas.Editar)
            .Produces<CrearProyecto.CrearProyectoResponse>(201).ProducesProblem(400);

        g.MapGet("/", async (ListarProyectos.Handler h, CancellationToken ct) =>
                (await h.Handle(new ListarProyectos.ListarProyectosQuery(), ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<ProyectoResumen>>();
    }
}
