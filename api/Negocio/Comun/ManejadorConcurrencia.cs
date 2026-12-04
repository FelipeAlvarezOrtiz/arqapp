using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Comun;

public sealed class ManejadorConcurrencia : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        if (ex is not DbUpdateConcurrencyException) return false;
        await TypedResults.Problem(detail: "Otra persona modificó esto; recarga.", statusCode: 409).ExecuteAsync(ctx);
        return true;
    }
}
