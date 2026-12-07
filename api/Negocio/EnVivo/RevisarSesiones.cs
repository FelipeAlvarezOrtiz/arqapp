using ArqApp.Datos;
using Microsoft.AspNetCore.Identity;

namespace ArqApp.Negocio.EnVivo;

/// Una conexión en vivo no vuelve a pasar por la cookie: cada minuto, como la cookie (SecurityStampValidator),
/// se revisa el sello de seguridad y se cierran las conexiones de una sesión cerrada en otro lado.
public sealed class RevisarSesiones(Presencia presencia, IServiceScopeFactory scopes, TimeProvider reloj, ILogger<RevisarSesiones> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), reloj);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                foreach (var c in presencia.Todas())
                {
                    using var scope = scopes.CreateScope();
                    var sm = scope.ServiceProvider.GetRequiredService<SignInManager<Usuario>>();
                    if (c.Ctx.User is not { } u || await sm.ValidateSecurityStampAsync(u) is null) c.Ctx.Abort();
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "No se pudieron revisar las sesiones en vivo."); // se reintenta en el próximo minuto
            }
        }
    }
}
