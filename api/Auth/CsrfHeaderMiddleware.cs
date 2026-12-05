namespace ArqApp.Auth;

/// Toda request que modifica datos bajo /api debe traer X-ArqApp: 1. Un formulario de otro sitio no puede ponerlo.
public sealed class CsrfHeaderMiddleware(RequestDelegate next)
{
    public const string Header = "X-ArqApp";

    public Task InvokeAsync(HttpContext ctx)
    {
        var m = ctx.Request.Method;
        var modifica = HttpMethods.IsPost(m) || HttpMethods.IsPut(m) || HttpMethods.IsPatch(m) || HttpMethods.IsDelete(m);
        if (modifica && ctx.Request.Path.StartsWithSegments("/api") && ctx.Request.Headers[Header] != "1"
            && !ctx.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) // un navegador no envía Bearer por sí solo
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
        return next(ctx);
    }
}
