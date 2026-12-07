using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.Edicion;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class EdicionTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    private async Task<Guid> Abierto() => await _e.Deploy(await _e.Proyecto("AURORA"), EstadoDeploy.Borrador);

    /// Un componente heredado: su base vive en otro diseño del proyecto.
    private async Task<Componente> Heredado(Guid deploy, string tipo, string nombre, Guid? parent = null)
    {
        using var db = _e.F.NuevoDb();
        var proyecto = await db.Deploys.Where(x => x.Id == deploy).Select(x => x.ProyectoId).SingleAsync();
        var anterior = await _e.Deploy(proyecto, EstadoDeploy.Desplegado, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        var b = await _e.Componente(anterior, tipo, nombre, estado: EstadoCambio.Existente);
        return await _e.Componente(deploy, tipo, nombre, parent, b.PiezaId, b.Id, EstadoCambio.Existente);
    }

    private async Task<T> Leer<T>(Guid id) where T : class
    {
        using var db = _e.F.NuevoDb();
        return await db.Set<T>().AsNoTracking().SingleAsync(x => EF.Property<Guid>(x, "Id") == id);
    }

    [Fact]
    public async Task CrearComponente_CreaPiezaYComponenteNuevo()
    {
        var d = await Abierto();
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PostAsJsonAsync($"/api/deploys/{d}/componentes", new { tipo = "api", nombre = " polizas-api " });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var resp = (await r.Content.ReadFromJsonAsync<CrearComponente.CrearComponenteResponse>(Json))!;
        var comp = await Leer<Componente>(resp.Id);
        Assert.Equal("polizas-api", comp.Nombre);
        Assert.Equal(EstadoCambio.Nuevo, comp.EstadoCambio);
        Assert.Equal(resp.PiezaId, comp.PiezaId);
        var pieza = await Leer<Pieza>(resp.PiezaId);
        using var db = _e.F.NuevoDb();
        Assert.Equal(await db.Deploys.Where(x => x.Id == d).Select(x => x.ProyectoId).SingleAsync(), pieza.ProyectoDuenoId);
    }

    [Fact]
    public async Task CrearComponente_HijoNoPermitido_400()
    {
        var d = await Abierto();
        var api = await _e.Componente(d, "api", "polizas-api");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PostAsJsonAsync($"/api/deploys/{d}/componentes", new { tipo = "tabla", nombre = "POLIZA", parentId = api.Id });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task CrearComponente_TipoDesconocido_400()
    {
        var d = await Abierto();
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PostAsJsonAsync($"/api/deploys/{d}/componentes", new { tipo = "marciano", nombre = "X" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task EditarHeredado_PasaAModificado()
    {
        var d = await Abierto();
        var api = await Heredado(d, "api", "polizas-api");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PatchAsJsonAsync($"/api/componentes/{api.Id}", new { version = (await Leer<Componente>(api.Id)).Version, descripcion = "nueva" }, Json);
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        var e = await Leer<Componente>(api.Id);
        Assert.Equal(EstadoCambio.Modificado, e.EstadoCambio);
        Assert.Equal("nueva", e.Descripcion);
    }

    [Fact]
    public async Task EditarComponente_VersionVieja_409()
    {
        var d = await Abierto();
        var api = await _e.Componente(d, "api", "polizas-api");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var v = (await Leer<Componente>(api.Id)).Version;
        Assert.Equal(HttpStatusCode.NoContent, (await c.PatchAsJsonAsync($"/api/componentes/{api.Id}", new { version = v, nombre = "a" }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.PatchAsJsonAsync($"/api/componentes/{api.Id}", new { version = v, nombre = "b" }, Json)).StatusCode);
        Assert.Equal("a", (await Leer<Componente>(api.Id)).Nombre);
    }

    [Theory]
    [InlineData(EstadoDeploy.Aprobado)]
    [InlineData(EstadoDeploy.Desplegado)]
    public async Task EditarComponente_DisenoCerrado_409(EstadoDeploy estado)
    {
        var d = await _e.Deploy(await _e.Proyecto("AURORA"), estado, estado == EstadoDeploy.Desplegado ? new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero) : null);
        var api = await _e.Componente(d, "api", "polizas-api");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PatchAsJsonAsync($"/api/componentes/{api.Id}", new { version = (await Leer<Componente>(api.Id)).Version, nombre = "x" }, Json);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("polizas-api", (await Leer<Componente>(api.Id)).Nombre);
        Assert.Equal(HttpStatusCode.Conflict, (await c.DeleteAsync($"/api/componentes/{api.Id}")).StatusCode);
    }

    [Fact]
    public async Task EliminarNuevo_BorraSubarbolYRelaciones()
    {
        var d = await Abierto();
        var bd = await _e.Componente(d, "db", "aurora-db");
        var tabla = await _e.Componente(d, "tabla", "POLIZA", parent: bd.Id);
        var api = await _e.Componente(d, "api", "polizas-api");
        var rel = await _e.Relacion(d, api.Id, tabla.Id, "datos");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/componentes/{bd.Id}")).StatusCode);
        using var db = _e.F.NuevoDb();
        Assert.Equal([api.Id], await db.Componentes.Where(x => x.DeployId == d).Select(x => x.Id).ToListAsync());
        Assert.Empty(await db.Relaciones.Where(x => x.Id == rel.Id).ToListAsync());
    }

    [Fact]
    public async Task EliminarHeredado_MarcaBajaSubarbol()
    {
        var d = await Abierto();
        var bd = await Heredado(d, "db", "aurora-db");
        var t1 = await Heredado(d, "tabla", "POLIZA", bd.Id);
        var t2 = await _e.Componente(d, "tabla", "NUEVA", parent: bd.Id);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/componentes/{bd.Id}")).StatusCode);
        Assert.Equal(EstadoCambio.Baja, (await Leer<Componente>(bd.Id)).EstadoCambio);
        Assert.Equal(EstadoCambio.Baja, (await Leer<Componente>(t1.Id)).EstadoCambio);
        using var db = _e.F.NuevoDb();
        Assert.False(await db.Componentes.AnyAsync(x => x.Id == t2.Id));
    }

    [Fact]
    public async Task EliminarHeredado_RelacionesDelSubarbol_HeredadasABajaYNuevasSeBorran()
    {
        var d = await Abierto();
        var api = await Heredado(d, "api", "polizas-api");
        var bd = await Heredado(d, "db", "aurora-db");
        var t1 = await Heredado(d, "tabla", "POLIZA", bd.Id);
        var heredada = await _e.Relacion(d, api.Id, t1.Id, "datos", estado: EstadoCambio.Existente);
        var nueva = await _e.Relacion(d, api.Id, t1.Id, "usa");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/componentes/{bd.Id}")).StatusCode);
        Assert.Equal(EstadoCambio.Baja, (await Leer<Relacion>(heredada.Id)).EstadoCambio);
        using var db = _e.F.NuevoDb();
        Assert.False(await db.Relaciones.AnyAsync(x => x.Id == nueva.Id));
    }

    [Fact]
    public async Task EditarComponente_Baja_CascadaComoEliminar()
    {
        var d = await Abierto();
        var bd = await Heredado(d, "db", "aurora-db");
        var t1 = await Heredado(d, "tabla", "POLIZA", bd.Id);
        var t2 = await _e.Componente(d, "tabla", "NUEVA", parent: bd.Id);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PatchAsJsonAsync($"/api/componentes/{bd.Id}", new { version = (await Leer<Componente>(bd.Id)).Version, estadoCambio = "Baja" }, Json);
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.Equal(EstadoCambio.Baja, (await Leer<Componente>(t1.Id)).EstadoCambio);
        using var db = _e.F.NuevoDb();
        Assert.False(await db.Componentes.AnyAsync(x => x.Id == t2.Id));
    }

    [Fact]
    public async Task EditarComponente_RestaurarBajoPadreEnBaja_400()
    {
        var d = await Abierto();
        var bd = await Heredado(d, "db", "aurora-db");
        var t1 = await Heredado(d, "tabla", "POLIZA", bd.Id);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/componentes/{bd.Id}")).StatusCode);
        var r = await c.PatchAsJsonAsync($"/api/componentes/{t1.Id}", new { version = (await Leer<Componente>(t1.Id)).Version, estadoCambio = "Existente" }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(EstadoCambio.Baja, (await Leer<Componente>(t1.Id)).EstadoCambio);
    }

    [Fact]
    public async Task CrearRelacion_InfiereTipo()
    {
        var d = await Abierto();
        var api = await _e.Componente(d, "api", "polizas-api");
        var ep = await _e.Componente(d, "endpoint", "/polizas", parent: api.Id);
        var bd = await _e.Componente(d, "db", "aurora-db");
        var tabla = await _e.Componente(d, "tabla", "POLIZA", parent: bd.Id);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PostAsJsonAsync($"/api/deploys/{d}/relaciones", new { origenId = ep.Id, destinoId = tabla.Id });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var rel = await Leer<Relacion>((await r.Content.ReadFromJsonAsync<CrearRelacion.CrearRelacionResponse>(Json))!.Id);
        Assert.Equal("datos", rel.Tipo);
        Assert.Equal(EstadoCambio.Nuevo, rel.EstadoCambio);
    }

    [Fact]
    public async Task CrearRelacion_EntreDisenos_400()
    {
        var d = await Abierto();
        var otro = await Abierto();
        var a = await _e.Componente(d, "api", "a");
        var b = await _e.Componente(otro, "api", "b");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PostAsJsonAsync($"/api/deploys/{d}/relaciones", new { origenId = a.Id, destinoId = b.Id });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task EditarYEliminarRelacion_HeredadaVsNueva()
    {
        var d = await Abierto();
        var a = await _e.Componente(d, "api", "a");
        var b = await _e.Componente(d, "api", "b");
        var rel = await _e.Relacion(d, a.Id, b.Id, "rest");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        using (var db = _e.F.NuevoDb(_e.Editor)) { (await db.Relaciones.SingleAsync(x => x.Id == rel.Id)).EstadoCambio = EstadoCambio.Existente; await db.SaveChangesAsync(); }
        var r = await c.PatchAsJsonAsync($"/api/relaciones/{rel.Id}", new { version = (await Leer<Relacion>(rel.Id)).Version, orden = 2 }, Json);
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        var e = await Leer<Relacion>(rel.Id);
        Assert.Equal((EstadoCambio.Modificado, 2), (e.EstadoCambio, e.Orden));
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/relaciones/{rel.Id}")).StatusCode);
        Assert.Equal(EstadoCambio.Baja, (await Leer<Relacion>(rel.Id)).EstadoCambio);

        var nueva = await _e.Relacion(d, b.Id, a.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/relaciones/{nueva.Id}")).StatusCode);
        using var db2 = _e.F.NuevoDb();
        Assert.False(await db2.Relaciones.AnyAsync(x => x.Id == nueva.Id));
    }

    [Fact]
    public async Task GuardarVista_MezclaPorEntradaYSinOperacion()
    {
        var d = await Abierto();
        var api = await _e.Componente(d, "api", "polizas-api");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        async Task Patch(object body) =>
            Assert.Equal(HttpStatusCode.NoContent, (await c.PatchAsJsonAsync($"/api/deploys/{d}/vistas", body)).StatusCode);
        await Patch(new { componenteId = api.Id, cambios = new { nodos = new { a = new { x = 1 } } } });
        await Patch(new { componenteId = api.Id, cambios = new { nodos = new { b = new { x = 2 } } } });
        await Patch(new { componenteId = api.Id, cambios = new { nodos = new Dictionary<string, object?> { ["a"] = null } } });
        await Patch(new { cambios = new { orden = "columnas" } });
        using var db = _e.F.NuevoDb();
        var vistas = await db.Vistas.Where(v => v.DeployId == d).ToListAsync();
        Assert.Equal(2, vistas.Count);
        var nodos = vistas.Single(v => v.ComponenteId == api.Id).Layout["nodos"]!.AsObject();
        Assert.Equal(["b"], nodos.Select(n => n.Key));
        Assert.Equal("columnas", vistas.Single(v => v.ComponenteId == null).Layout["orden"]!.GetValue<string>());
        Assert.False(await db.Operaciones.AnyAsync(o => o.DeployId == d && o.Entidad == "vista"));
    }

    [Fact]
    public async Task Edicion_QuedaComoOperacionFirmada()
    {
        var d = await Abierto();
        var id = await _e.F.CrearUsuario(Roles.Arquitecto, "Carla");
        string email;
        using (var db0 = _e.F.NuevoDb()) email = db0.Users.Single(u => u.Id == id).Email!;
        var c = _e.F.ClienteSinCsrf();
        c.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.Header, "1");
        (await c.PostAsJsonAsync("/api/auth/login", new { email, password = ApiFactory.Clave })).EnsureSuccessStatusCode();
        var r = await c.PostAsJsonAsync($"/api/deploys/{d}/componentes", new { tipo = "api", nombre = "polizas-api" });
        var nuevo = (await r.Content.ReadFromJsonAsync<CrearComponente.CrearComponenteResponse>(Json))!;
        using var db = _e.F.NuevoDb();
        var op = await db.Operaciones.SingleAsync(o => o.EntidadId == nuevo.Id);
        Assert.Equal(TipoOperacion.Crear, op.Tipo);
        Assert.Equal(id, op.UsuarioId);
    }
}
