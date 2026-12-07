using Microsoft.AspNetCore.SignalR;

namespace ArqApp.Negocio.EnVivo;

/// Junta los diseños que cambiaron en esta request (cada operación firmada los marca) y avisa al terminarla,
/// ya confirmada la transacción. Así cubre la web y el MCP sin tocar cada endpoint.
public sealed class AvisoCambios(IHubContext<DisenoHub> hub)
{
    /// El front manda su id de conexión de SignalR: el aviso no vuelve a la pestaña que hizo el cambio (sí a sus otras pestañas).
    public const string Header = "X-Conexion";

    private readonly HashSet<Guid> _deploys = [];

    public void Marcar(Guid deployId) => _deploys.Add(deployId);

    public async Task EnviarAsync(string? conexionOrigen)
    {
        foreach (var id in _deploys)
        {
            var g = string.IsNullOrEmpty(conexionOrigen) ? hub.Clients.Group(Presencia.Grupo(id)) : hub.Clients.GroupExcept(Presencia.Grupo(id), conexionOrigen);
            await g.SendAsync("Cambio", id);
        }
        _deploys.Clear();
    }
}
