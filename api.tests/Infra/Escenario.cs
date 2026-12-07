using System.Text.Json.Nodes;
using ArqApp.Auth;
using ArqApp.Datos;

namespace ArqApp.Tests.Infra;

/// Datos de prueba creados directo en la BD, firmados por Ana (JP); Ana y Beto (Dev) son miembros de todo proyecto creado aquí. Cada instancia tiene su propia API y base de datos.
public sealed class Escenario(PostgresFixture pg) : IAsyncLifetime
{
    public ApiFactory F { get; } = new(pg);
    public Guid Editor { get; private set; }
    public Guid Editor2 { get; private set; }

    public async Task InitializeAsync()
    {
        Editor = await F.CrearUsuario(Roles.JP, "Ana");
        Editor2 = await F.CrearUsuario(Roles.Dev, "Beto");
    }

    public Task DisposeAsync() { F.Dispose(); return Task.CompletedTask; }

    private async Task<T> Guardar<T>(T e) where T : notnull
    {
        using var db = F.NuevoDb(Editor);
        db.Add(e);
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<Guid> Proyecto(string nombre)
    {
        var id = (await Guardar(new Proyecto { Id = Guid.NewGuid(), Nombre = nombre, Origen = OrigenProyecto.AsIs, CreadoEn = F.Reloj.GetUtcNow(), CreadoPor = Editor })).Id;
        foreach (var u in new[] { Editor, Editor2 })
            await Guardar(new MiembroProyecto { Id = Guid.NewGuid(), ProyectoId = id, UsuarioId = u, CreadoEn = F.Reloj.GetUtcNow() });
        return id;
    }

    public async Task<Guid> Deploy(Guid proyecto, EstadoDeploy estado, DateTimeOffset? desplegadoEn = null, string? codigo = null) =>
        (await Guardar(new Deploy
        {
            Id = Guid.NewGuid(), ProyectoId = proyecto, Codigo = codigo, Nombre = codigo ?? "Diseño", Estado = estado,
            Fecha = new DateOnly(2026, 12, 4), DesplegadoEn = desplegadoEn, CreadoEn = F.Reloj.GetUtcNow(), CreadoPor = Editor,
        })).Id;

    /// Si no se da `pieza`, crea una nueva cuyo dueño es el proyecto del deploy.
    public async Task<Componente> Componente(Guid deploy, string tipo, string nombre, Guid? parent = null, Guid? pieza = null,
        Guid? baseId = null, EstadoCambio estado = EstadoCambio.Nuevo, JsonObject? props = null)
    {
        if (pieza is null)
        {
            using var db = F.NuevoDb(Editor);
            var proyecto = db.Deploys.Where(d => d.Id == deploy).Select(d => d.ProyectoId).Single();
            pieza = (await Guardar(new Pieza { Id = Guid.NewGuid(), Tipo = tipo, ProyectoDuenoId = proyecto, CreadoEn = F.Reloj.GetUtcNow() })).Id;
        }
        return await Guardar(new Componente
        {
            Id = Guid.NewGuid(), DeployId = deploy, PiezaId = pieza.Value, BaseId = baseId, ParentId = parent, Tipo = tipo, Nombre = nombre,
            EstadoCambio = estado, Props = props ?? [], CreadoPor = Editor, ModificadoPor = Editor, ModificadoEn = F.Reloj.GetUtcNow(),
        });
    }

    public Task<Relacion> Relacion(Guid deploy, Guid origen, Guid destino, string tipo = "rest", int? orden = null, EstadoCambio estado = EstadoCambio.Nuevo) =>
        Guardar(new Relacion
        {
            Id = Guid.NewGuid(), DeployId = deploy, OrigenId = origen, DestinoId = destino, Tipo = tipo, Orden = orden,
            EstadoCambio = estado, CreadoPor = Editor, ModificadoPor = Editor, ModificadoEn = F.Reloj.GetUtcNow(),
        });
}
