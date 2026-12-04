namespace ArqApp.Catalogo;

public static class CatalogoEndpoints
{
    public static void MapCatalogo(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/catalogo", (CatalogoTipos c) => Results.Text(c.Json, "application/json"))
            .RequireAuthorization();
}
