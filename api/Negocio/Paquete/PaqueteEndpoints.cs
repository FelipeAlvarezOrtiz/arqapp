using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Paquete;

public static class PaqueteEndpoints
{
    public static void MapPaquete(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/deploys/{id:guid}/paquete", async (Guid id, GenerarPaquete.Handler h, CancellationToken ct) =>
                (await h.Handle(id, ct)).ToHttp(p => TypedResults.File(p.Zip, "application/zip", p.NombreArchivo)))
            .RequireAuthorization()
            .Produces<byte[]>(200, "application/zip").ProducesProblem(404).ProducesProblem(409);
    }
}
