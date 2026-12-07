using System.Security.Claims;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using ArqApp.Operaciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.EnVivo;

/// Presencia en vivo en un diseño: una conexión es un diseño abierto. Los mensajes de cursor y arrastre no tocan la base.
/// Mismo origen y la cookie de sesión (sin tokens en la URL).
[Authorize]
public sealed class DisenoHub(Presencia presencia, AppDbContext db, Acceso acceso, ContextoOperacion firma) : Hub
{
    public async Task<Entrada> Entrar(Guid deployId)
    {
        var u = Guid.Parse(Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var proyecto = await db.Deploys.Where(d => d.Id == deployId).Select(d => (Guid?)d.ProyectoId).FirstOrDefaultAsync()
            ?? throw new HubException("El diseño no existe.");
        // Las invocaciones del hub no pasan por el middleware que firma: Acceso necesita saber quién es.
        firma.UsuarioId = u;
        var puede = await acceso.EditaAsync(proyecto);
        var nombre = await db.Users.Where(x => x.Id == u).Select(x => x.Nombre).SingleAsync();

        await SalirDeAntes();
        var e = presencia.Entrar(Context, deployId, proyecto, u, nombre, puede);
        await Groups.AddToGroupAsync(Context.ConnectionId, Presencia.Grupo(deployId));
        await presencia.AvisarAsync(deployId);
        return e;
    }

    public async Task Nivel(Guid? componenteId)
    {
        if (presencia.De(Context.ConnectionId) is not { } c) return;
        presencia.Nivel(c, componenteId);
        await presencia.AvisarAsync(c.DeployId);
    }

    public async Task Seleccion(Guid[] ids)
    {
        if (presencia.De(Context.ConnectionId) is not { } c) return;
        presencia.Seleccion(c, ids.Take(50).ToArray());
        await presencia.AvisarAsync(c.DeployId);
    }

    /// Toma la caja que se edita en el panel (o la suelta con null). false: otra persona ya la tiene.
    public async Task<bool> Editando(Guid? componenteId)
    {
        if (presencia.De(Context.ConnectionId) is not { } c || !presencia.Editando(c, componenteId)) return false;
        await presencia.AvisarAsync(c.DeployId);
        return true;
    }

    public Task Cursor(double x, double y) =>
        presencia.De(Context.ConnectionId) is { } c
            ? Clients.OthersInGroup(Presencia.Grupo(c.DeployId)).SendAsync("Cursor", c.UsuarioId, x, y)
            : Task.CompletedTask;

    /// Solo quien edita arrastra; x, y: esquina superior izquierda de la caja, en coordenadas del diagrama.
    public Task Arrastre(Guid componenteId, double x, double y) =>
        presencia.De(Context.ConnectionId) is { } c && presencia.Edita(c)
            ? Clients.OthersInGroup(Presencia.Grupo(c.DeployId)).SendAsync("Arrastre", c.UsuarioId, componenteId, x, y)
            : Task.CompletedTask;

    public async Task<bool> PasarAEditar()
    {
        if (presencia.De(Context.ConnectionId) is not { } c || !presencia.PasarAEditar(c)) return false;
        await presencia.AvisarAsync(c.DeployId);
        return true;
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await SalirDeAntes();
        await base.OnDisconnectedAsync(exception);
    }

    private async Task SalirDeAntes()
    {
        if (presencia.Salir(Context.ConnectionId) is not { } r) return;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, Presencia.Grupo(r.DeployId));
        await presencia.AvisarAsync(r.DeployId, r.CupoLibre);
    }
}
