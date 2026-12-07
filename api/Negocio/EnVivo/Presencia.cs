using ArqApp.Negocio.Comun;
using ArqApp.Operaciones;
using Microsoft.AspNetCore.SignalR;

namespace ArqApp.Negocio.EnVivo;

/// Quién está en cada diseño, en memoria (spec de presencia en vivo): efímera, nunca va a la base.
/// Cupo y color van por usuario: la misma persona con dos pestañas ocupa un cupo y tiene un solo avatar.
/// shortcut: una sola instancia de la API; con varias, va el backplane de Redis de SignalR.
public sealed class Presencia(IHubContext<DisenoHub> hub, IServiceScopeFactory scopes)
{
    public const int MaxEditando = 6;
    private const int Colores = 6;

    public sealed record Conexion(string Id, Guid DeployId, Guid ProyectoId, Guid UsuarioId, string Nombre, HubCallerContext Ctx)
    {
        public Guid? Nivel { get; set; }
        public Guid[] Seleccion { get; set; } = [];
        public long Actividad { get; set; }
    }

    private sealed class Participante(int color)
    {
        public int Color { get; } = color;
        public bool PuedeEditar { get; set; }
        public bool Edita { get; set; }
        /// Caja que tiene tomada porque la está editando en el panel (solo aviso; la API no lo exige).
        public Guid? Editando { get; set; }
    }

    private readonly Lock _l = new();
    private readonly Dictionary<string, Conexion> _con = [];
    private readonly Dictionary<(Guid Deploy, Guid Usuario), Participante> _part = [];
    private long _reloj;

    public static string Grupo(Guid deployId) => $"diseno:{deployId}";

    public Entrada Entrar(HubCallerContext ctx, Guid deployId, Guid proyectoId, Guid usuarioId, string nombre, bool puedeEditar)
    {
        lock (_l)
        {
            if (!_part.TryGetValue((deployId, usuarioId), out var p))
            {
                var usados = _part.Where(x => x.Key.Deploy == deployId).Select(x => x.Value.Color).ToHashSet();
                var libre = Enumerable.Range(1, Colores).FirstOrDefault(c => !usados.Contains(c));
                _part[(deployId, usuarioId)] = p = new Participante(libre > 0 ? libre : usados.Count % Colores + 1);
            }
            p.PuedeEditar = puedeEditar;
            p.Edita = puedeEditar && (p.Edita || CuantosEditan(deployId) < MaxEditando);
            _con[ctx.ConnectionId] = new Conexion(ctx.ConnectionId, deployId, proyectoId, usuarioId, nombre, ctx) { Actividad = ++_reloj };
            return new Entrada(p.Color, p.Edita, puedeEditar && !p.Edita);
        }
    }

    /// Saca la conexión. Devuelve el diseño y si se liberó un cupo de edición (era la última conexión de un editor).
    public (Guid DeployId, bool CupoLibre)? Salir(string conexion)
    {
        lock (_l)
        {
            if (!_con.Remove(conexion, out var c)) return null;
            if (_con.Values.Any(x => x.DeployId == c.DeployId && x.UsuarioId == c.UsuarioId)) return (c.DeployId, false);
            _part.Remove((c.DeployId, c.UsuarioId), out var p);
            return (c.DeployId, p?.Edita == true);
        }
    }

    public Conexion? De(string conexion) { lock (_l) return _con.GetValueOrDefault(conexion); }

    public bool Edita(Conexion c) { lock (_l) return _part.TryGetValue((c.DeployId, c.UsuarioId), out var p) && p.Edita; }

    public void Nivel(Conexion c, Guid? nivel) { lock (_l) { c.Nivel = nivel; c.Actividad = ++_reloj; } }

    public void Seleccion(Conexion c, Guid[] ids) { lock (_l) { c.Seleccion = ids; c.Actividad = ++_reloj; } }

    /// Toma (o suelta, con null) una caja para editarla. Se concede solo si nadie más la tiene en ese diseño.
    public bool Editando(Conexion c, Guid? componenteId)
    {
        lock (_l)
        {
            if (!_part.TryGetValue((c.DeployId, c.UsuarioId), out var p)) return false;
            if (componenteId is not null && (!p.Edita || _part.Any(x => x.Key.Deploy == c.DeployId && x.Key.Usuario != c.UsuarioId && x.Value.Editando == componenteId)))
                return false;
            p.Editando = componenteId;
            c.Actividad = ++_reloj;
            return true;
        }
    }

    /// Quien miraba por falta de cupo pide editar: se vuelve a revisar el cupo.
    public bool PasarAEditar(Conexion c)
    {
        lock (_l)
        {
            if (!_part.TryGetValue((c.DeployId, c.UsuarioId), out var p) || !p.PuedeEditar) return false;
            return p.Edita = p.Edita || CuantosEditan(c.DeployId) < MaxEditando;
        }
    }

    /// Una fila por persona; nivel y selección de la pestaña que habló último.
    public IReadOnlyList<Presente> Presentes(Guid deployId)
    {
        lock (_l)
            return _con.Values.Where(c => c.DeployId == deployId).GroupBy(c => c.UsuarioId)
                .Select(g => g.MaxBy(c => c.Actividad)!)
                .Select(c => { var p = _part[(deployId, c.UsuarioId)]; return new Presente(c.UsuarioId, c.Nombre, p.Color, c.Nivel, p.Edita, c.Seleccion, p.Editando); })
                .ToList();
    }

    public IReadOnlyList<Conexion> DeUsuario(Guid usuarioId) { lock (_l) return _con.Values.Where(c => c.UsuarioId == usuarioId).ToList(); }

    public IReadOnlyList<Conexion> Todas() { lock (_l) return _con.Values.ToList(); }

    /// Cierra todas las conexiones de la persona (logout, cuenta bloqueada). OnDisconnectedAsync la saca de cada diseño.
    public void Cerrar(Guid usuarioId)
    {
        foreach (var c in DeUsuario(usuarioId)) c.Ctx.Abort();
    }

    /// Cambió su rol o su pertenencia a un proyecto: se recalcula si edita en cada diseño abierto, sin expulsarla
    /// (cualquier sesión puede ver cualquier diseño). Quien deja de editar pasa a mirar y libera su cupo.
    public async Task ReevaluarAsync(Guid usuarioId, CancellationToken ct = default)
    {
        foreach (var g in DeUsuario(usuarioId).GroupBy(c => (c.DeployId, c.ProyectoId)))
        {
            bool puede;
            using (var scope = scopes.CreateScope())
            {
                scope.ServiceProvider.GetRequiredService<ContextoOperacion>().UsuarioId = usuarioId;
                puede = await scope.ServiceProvider.GetRequiredService<Acceso>().EditaAsync(g.Key.ProyectoId, ct);
            }
            bool edita, liberado;
            lock (_l)
            {
                if (!_part.TryGetValue((g.Key.DeployId, usuarioId), out var p)) continue;
                var antes = p.Edita;
                p.PuedeEditar = puede;
                p.Edita = puede && (antes || CuantosEditan(g.Key.DeployId) < MaxEditando);
                if (!p.Edita) p.Editando = null;
                (edita, liberado) = (p.Edita, antes && !p.Edita);
            }
            await hub.Clients.Clients(g.Select(c => c.Id).ToList()).SendAsync("Permiso", new Entrada(0, edita, puede && !edita), ct);
            await AvisarAsync(g.Key.DeployId, liberado);
        }
    }

    /// Avisa al grupo quién está y, si se liberó un cupo, a quienes miran por falta de cupo.
    public async Task AvisarAsync(Guid deployId, bool cupoLibre = false)
    {
        await hub.Clients.Group(Grupo(deployId)).SendAsync("Presentes", Presentes(deployId));
        if (!cupoLibre) return;
        List<string> esperan;
        lock (_l)
            esperan = _con.Values.Where(c => c.DeployId == deployId && _part[(deployId, c.UsuarioId)] is { PuedeEditar: true, Edita: false }).Select(c => c.Id).ToList();
        if (esperan.Count > 0) await hub.Clients.Clients(esperan).SendAsync("CupoLibre");
    }

    private int CuantosEditan(Guid deployId) => _part.Count(x => x.Key.Deploy == deployId && x.Value.Edita);
}

public sealed record Entrada(int Color, bool Edita, bool SinCupo);

public sealed record Presente(Guid UsuarioId, string Nombre, int Color, Guid? Nivel, bool Edita, Guid[] Seleccion, Guid? Editando);
