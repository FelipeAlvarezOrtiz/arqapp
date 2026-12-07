using ArqApp.Auth;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Edicion;

public static class EdicionEndpoints
{
    public static void MapEdicion(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").RequireAuthorization(Politicas.Editar);

        g.MapPost("/deploys/{id:guid}/componentes", async (Guid id, CrearComponente.CrearComponenteCommand c, CrearComponente.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp(r => TypedResults.Created($"/api/componentes/{r.Id}", r)))
            .Produces<CrearComponente.CrearComponenteResponse>(201).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        g.MapPatch("/componentes/{id:guid}", async (Guid id, EditarComponente.EditarComponenteCommand c, EditarComponente.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp())
            .Produces(204).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        g.MapDelete("/componentes/{id:guid}", async (Guid id, EliminarComponente.Handler h, CancellationToken ct) =>
                (await h.Handle(id, ct)).ToHttp())
            .Produces(204).ProducesProblem(404).ProducesProblem(409);

        g.MapPost("/deploys/{id:guid}/relaciones", async (Guid id, CrearRelacion.CrearRelacionCommand c, CrearRelacion.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp(r => TypedResults.Created($"/api/relaciones/{r.Id}", r)))
            .Produces<CrearRelacion.CrearRelacionResponse>(201).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        g.MapPatch("/relaciones/{id:guid}", async (Guid id, EditarRelacion.EditarRelacionCommand c, EditarRelacion.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp())
            .Produces(204).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        g.MapDelete("/relaciones/{id:guid}", async (Guid id, EliminarRelacion.Handler h, CancellationToken ct) =>
                (await h.Handle(id, ct)).ToHttp())
            .Produces(204).ProducesProblem(404).ProducesProblem(409);

        g.MapPatch("/deploys/{id:guid}/vistas", async (Guid id, GuardarVista.GuardarVistaCommand c, GuardarVista.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp())
            .Produces(204).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
    }
}
