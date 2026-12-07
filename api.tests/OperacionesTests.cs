using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Operaciones;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class OperacionesTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly ApiFactory _f = new(pg);
    private Guid _a, _b, _deploy, _pieza;

    public async Task InitializeAsync()
    {
        _a = await _f.CrearUsuario(Roles.Arquitecto, "Ana");
        _b = await _f.CrearUsuario(Roles.Arquitecto, "Beto");
        using var db = _f.NuevoDb(_a);
        var ahora = _f.Reloj.GetUtcNow();
        var p = new Proyecto { Id = Guid.NewGuid(), Nombre = "AURORA", Origen = OrigenProyecto.AsIs, CreadoEn = ahora };
        var pieza = new Pieza { Id = Guid.NewGuid(), Tipo = "api", ProyectoDuenoId = p.Id, CreadoEn = ahora };
        var d = new Deploy { Id = Guid.NewGuid(), ProyectoId = p.Id, Nombre = "As-is", Fecha = new DateOnly(2026, 12, 4), CreadoEn = ahora };
        db.AddRange(p, pieza, d);
        await db.SaveChangesAsync();
        (_deploy, _pieza) = (d.Id, pieza.Id);
    }

    public Task DisposeAsync() { _f.Dispose(); return Task.CompletedTask; }

    private Componente Nuevo(string nombre) => new()
    {
        Id = Guid.NewGuid(), DeployId = _deploy, PiezaId = _pieza, Tipo = "api", Nombre = nombre, EstadoCambio = EstadoCambio.Nuevo,
    };

    /// Una request de `usuario` que crea el componente y devuelve su id.
    private async Task<Guid> Crear(Guid usuario, string nombre)
    {
        using var db = _f.NuevoDb(usuario);
        var c = Nuevo(nombre);
        db.Add(c);
        await db.SaveChangesAsync();
        return c.Id;
    }

    private async Task Renombrar(Guid usuario, Guid id, string nombre)
    {
        using var db = _f.NuevoDb(usuario);
        (await db.Componentes.SingleAsync(x => x.Id == id)).Nombre = nombre;
        await db.SaveChangesAsync();
    }

    private Task<ResultadoDeshacer> DeshacerComo(Guid usuario) => _f.Request(usuario).GetRequiredService<Deshacer>().DeshacerAsync(_deploy, usuario);
    private Task<ResultadoDeshacer> RehacerComo(Guid usuario) => _f.Request(usuario).GetRequiredService<Deshacer>().RehacerAsync(_deploy, usuario);

    [Fact]
    public async Task Mutacion_RegistraOperacionYAuditoria()
    {
        var id = await Crear(_a, "polizas-api");
        using var db = _f.NuevoDb();
        var op = await db.Operaciones.SingleAsync(o => o.EntidadId == id);
        Assert.Equal(TipoOperacion.Crear, op.Tipo);
        Assert.Equal("componente", op.Entidad);
        Assert.Equal(_a, op.UsuarioId);
        Assert.Equal(ViaOperacion.UI, op.Via);
        Assert.Equal("polizas-api", (string?)op.Despues!["nombre"]);
        Assert.Null(op.Antes);
        var c = await db.Componentes.SingleAsync(x => x.Id == id);
        Assert.Equal(_a, c.CreadoPor);
        Assert.Equal(_a, c.ModificadoPor);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero), c.ModificadoEn);
    }

    [Fact]
    public async Task Mutacion_SinUsuario_Lanza()
    {
        using var db = _f.NuevoDb();
        db.Add(Nuevo("sin-firma"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Deshacer_Creacion_EliminaElComponente()
    {
        var id = await Crear(_a, "polizas-api");
        var r = await DeshacerComo(_a);
        Assert.Equal(EstadoResultado.Hecho, r.Estado);
        using var db = _f.NuevoDb();
        Assert.False(await db.Componentes.AnyAsync(x => x.Id == id));
        Assert.True((await db.Operaciones.SingleAsync(o => o.EntidadId == id)).Deshecha);
    }

    [Fact]
    public async Task Deshacer_Modificacion_RestauraValores()
    {
        var id = await Crear(_a, "a");
        await Renombrar(_a, id, "b");
        Assert.Equal(EstadoResultado.Hecho, (await DeshacerComo(_a)).Estado);
        using var db = _f.NuevoDb();
        Assert.Equal("a", (await db.Componentes.SingleAsync(x => x.Id == id)).Nombre);
    }

    [Fact]
    public async Task Deshacer_EntidadTocadaPorOtro_SeRechaza()
    {
        var id = await Crear(_a, "a");
        await Renombrar(_a, id, "de-ana");
        await Renombrar(_b, id, "de-beto");
        var r = await DeshacerComo(_a);
        Assert.Equal(EstadoResultado.Rechazado, r.Estado);
        Assert.Equal("Beto", r.BloqueadoPor);
        using var db = _f.NuevoDb();
        Assert.Equal("de-beto", (await db.Componentes.SingleAsync(x => x.Id == id)).Nombre);
    }

    [Fact]
    public async Task Deshacer_Grupo_SeDeshaceCompleto()
    {
        Guid c1, c2, rel;
        using (var db = _f.NuevoDb(_a)) // una sola request = un grupo
        {
            var a = Nuevo("web");
            var b = Nuevo("api");
            var r = new Relacion { Id = Guid.NewGuid(), DeployId = _deploy, OrigenId = a.Id, DestinoId = b.Id, Tipo = "rest", EstadoCambio = EstadoCambio.Nuevo };
            db.AddRange(r, b, a); // orden desordenado a propósito
            await db.SaveChangesAsync();
            (c1, c2, rel) = (a.Id, b.Id, r.Id);
        }
        Assert.Equal(EstadoResultado.Hecho, (await DeshacerComo(_a)).Estado);
        using var db2 = _f.NuevoDb();
        Assert.False(await db2.Componentes.AnyAsync(x => x.Id == c1 || x.Id == c2));
        Assert.False(await db2.Relaciones.AnyAsync(x => x.Id == rel));
    }

    [Fact]
    public async Task Rehacer_TrasDeshacer_Restaura()
    {
        var id = await Crear(_a, "a");
        await Renombrar(_a, id, "b");
        await DeshacerComo(_a);
        Assert.Equal(EstadoResultado.Hecho, (await RehacerComo(_a)).Estado);
        using var db = _f.NuevoDb();
        Assert.Equal("b", (await db.Componentes.SingleAsync(x => x.Id == id)).Nombre);
    }

    [Fact]
    public async Task Rehacer_TrasNuevaOperacion_NadaQueHacer()
    {
        var id = await Crear(_a, "a");
        await Renombrar(_a, id, "b");
        await DeshacerComo(_a);
        await Renombrar(_a, id, "c");
        Assert.Equal(EstadoResultado.NadaQueHacer, (await RehacerComo(_a)).Estado);
    }

    [Fact]
    public async Task Deshacer_NoSeRegistraComoOperacion()
    {
        var id = await Crear(_a, "a");
        await Renombrar(_a, id, "b");
        int antes;
        using (var db = _f.NuevoDb()) antes = await db.Operaciones.CountAsync();
        await DeshacerComo(_a);
        using var db2 = _f.NuevoDb();
        Assert.Equal(antes, await db2.Operaciones.CountAsync());
    }

    [Fact]
    public async Task Deshacer_SinOperacionesPropias_NadaQueHacer()
    {
        await Crear(_a, "a");
        Assert.Equal(EstadoResultado.NadaQueHacer, (await DeshacerComo(_b)).Estado);
    }

    // ---- Hallazgos de la revisión final ----

    [Fact]
    public async Task Deshacer_NoReviveCambioDeshechoPorRehacerAjeno()
    {
        var id = await Crear(_a, "original");
        await Renombrar(_a, id, "de-ana");
        using (var db = _f.NuevoDb(_b))
        {
            (await db.Componentes.SingleAsync(x => x.Id == id)).Descripcion = "de-beto";
            await db.SaveChangesAsync();
        }
        Assert.Equal(EstadoResultado.Hecho, (await DeshacerComo(_b)).Estado);
        Assert.Equal(EstadoResultado.Hecho, (await DeshacerComo(_a)).Estado); // vuelve a "original"
        var r = await RehacerComo(_b); // su foto incluye "de-ana": no debe revivirla
        Assert.Equal(EstadoResultado.Rechazado, r.Estado);
        using var db2 = _f.NuevoDb();
        Assert.Equal("original", (await db2.Componentes.SingleAsync(x => x.Id == id)).Nombre);
    }

    [Fact]
    public async Task Deshacer_ConDependienteAjeno_SeRechaza()
    {
        var c = await Crear(_a, "api");
        using (var db = _f.NuevoDb(_b))
        {
            var d = Nuevo("web");
            db.AddRange(d, new Relacion { Id = Guid.NewGuid(), DeployId = _deploy, OrigenId = d.Id, DestinoId = c, Tipo = "rest", EstadoCambio = EstadoCambio.Nuevo });
            await db.SaveChangesAsync();
        }
        var r = await DeshacerComo(_a);
        Assert.Equal(EstadoResultado.Rechazado, r.Estado);
        using var db2 = _f.NuevoDb();
        Assert.True(await db2.Componentes.AnyAsync(x => x.Id == c));
    }

    [Fact]
    public async Task Deshacer_DeployCerrado_SeRechaza()
    {
        var id = await Crear(_a, "api");
        using (var db = _f.NuevoDb(_b))
        {
            (await db.Deploys.SingleAsync(x => x.Id == _deploy)).Estado = EstadoDeploy.Desplegado;
            await db.SaveChangesAsync();
        }
        Assert.Equal(EstadoResultado.Rechazado, (await DeshacerComo(_a)).Estado);
        using var db2 = _f.NuevoDb();
        Assert.True(await db2.Componentes.AnyAsync(x => x.Id == id));
    }

    [Fact]
    public async Task Deshacer_CreacionDeDeploy_SeRechaza()
    {
        var c = await _f.CrearUsuario(Roles.Arquitecto, "Carla");
        Guid nuevo;
        using (var db = _f.NuevoDb(c))
        {
            var proyecto = await db.Deploys.Where(x => x.Id == _deploy).Select(x => x.ProyectoId).SingleAsync();
            var d = new Deploy { Id = Guid.NewGuid(), ProyectoId = proyecto, Nombre = "Sprint 2", Fecha = new DateOnly(2026, 12, 5), CreadoEn = _f.Reloj.GetUtcNow() };
            db.Add(d);
            await db.SaveChangesAsync();
            nuevo = d.Id;
        }
        var r = await _f.Request(c).GetRequiredService<Deshacer>().DeshacerAsync(nuevo, c);
        Assert.Equal(EstadoResultado.Rechazado, r.Estado);
        using var db2 = _f.NuevoDb();
        Assert.True(await db2.Deploys.AnyAsync(x => x.Id == nuevo));
    }

    [Fact]
    public async Task Deshacer_ConRelojDeAltaPrecision_Funciona()
    {
        var id = await Crear(_a, "a");
        _f.Reloj.Advance(TimeSpan.FromTicks(1_234_567)); // fracción bajo el microsegundo, como TimeProvider.System
        await Renombrar(_a, id, "b");
        Assert.Equal(EstadoResultado.Hecho, (await DeshacerComo(_a)).Estado);
    }
}
