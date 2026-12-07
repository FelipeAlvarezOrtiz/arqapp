using System.Security.Claims;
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

        // Los dados de baja solo los ven Administrador y Arquitecto, y solo si los piden.
        g.MapGet("/", async (bool? bajas, ClaimsPrincipal yo, ListarProyectos.Handler h, CancellationToken ct) =>
                (await h.Handle(new ListarProyectos.ListarProyectosQuery(bajas == true && (yo.IsInRole(Roles.Administrador) || yo.IsInRole(Roles.Arquitecto))), ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<ProyectoResumen>>();

        g.MapPut("/{id:guid}/baja", async (Guid id, DarDeBaja.DarDeBajaCommand c, DarDeBaja.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp())
            .RequireAuthorization(Politicas.Gobernar)
            .Produces(204).ProducesProblem(404);

        g.MapPut("/{id:guid}/obsolescencia", async (Guid id, ProgramarObsolescencia.ProgramarObsolescenciaCommand c, ProgramarObsolescencia.Handler h, CancellationToken ct) =>
                (await h.Handle(id, c, ct)).ToHttp())
            .RequireAuthorization(Politicas.Gobernar)
            .Produces(204).ProducesProblem(404);

        g.MapGet("/{id:guid}/miembros", async (Guid id, HistorialMiembros.Handler h, CancellationToken ct) =>
                (await h.Handle(id, ct)).ToHttp())
            .RequireAuthorization()
            .Produces<IReadOnlyList<HistorialMiembros.Participante>>().ProducesProblem(404);

        g.MapPut("/{id:guid}/miembros/{usuarioId:guid}", async (Guid id, Guid usuarioId, Miembros.Handler h, CancellationToken ct) =>
                (await h.Agregar(id, usuarioId, ct)).ToHttp())
            .RequireAuthorization(Politicas.Editar)
            .Produces(204).ProducesProblem(400).ProducesProblem(403).ProducesProblem(404);

        g.MapDelete("/{id:guid}/miembros/{usuarioId:guid}", async (Guid id, Guid usuarioId, Miembros.Handler h, CancellationToken ct) =>
                (await h.Quitar(id, usuarioId, ct)).ToHttp())
            .RequireAuthorization(Politicas.Editar)
            .Produces(204).ProducesProblem(400).ProducesProblem(403).ProducesProblem(404);

        g.MapDelete("/{id:guid}", async (Guid id, EliminarProyecto.Handler h, CancellationToken ct) =>
                (await h.Handle(id, ct)).ToHttp())
            .RequireAuthorization(Politicas.Administrar)
            .Produces(204).ProducesProblem(404);
    }
}
