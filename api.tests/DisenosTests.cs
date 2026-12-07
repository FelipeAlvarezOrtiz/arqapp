using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.Disenos;
using ArqApp.Negocio.Proyectos;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class DisenosTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);
    private static readonly DateTimeOffset T = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    private record Base(Guid Proyecto, Guid Deploy, Componente Api, Componente Endpoint, Componente Bd, Componente Tabla);

    /// AURORA desplegado: polizas-api › GET /polizas/{id} --datos--> aurora-db › POLIZA.
    private async Task<Base> Aurora()
    {
        var p = await _e.Proyecto("AURORA");
        var d = await _e.Deploy(p, EstadoDeploy.Desplegado, T);
        var api = await _e.Componente(d, "api", "polizas-api", estado: EstadoCambio.Existente);
        var ep = await _e.Componente(d, "endpoint", "/polizas/{id}", parent: api.Id, estado: EstadoCambio.Existente);
        var bd = await _e.Componente(d, "db", "aurora-db", estado: EstadoCambio.Existente);
        var tabla = await _e.Componente(d, "tabla", "POLIZA", parent: bd.Id, estado: EstadoCambio.Existente);
        await _e.Relacion(d, ep.Id, tabla.Id, "datos");
        return new(p, d, api, ep, bd, tabla);
    }

    private async Task<Guid> CrearDiseno(HttpClient c, Guid proyecto)
    {
        var r = await c.PostAsJsonAsync($"/api/proyectos/{proyecto}/disenos", new { nombre = "Sprint 1" });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<CrearDiseno.CrearDisenoResponse>(Json))!.DisenoId;
    }

    [Fact]
    public async Task CrearProyecto_AsIs_CreaDisenoBorradorVacio()
    {
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PostAsJsonAsync("/api/proyectos", new { nombre = "AURORA", origen = "AsIs" });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var resp = (await r.Content.ReadFromJsonAsync<CrearProyecto.CrearProyectoResponse>(Json))!;

        using var db = _e.F.NuevoDb();
        var d = await db.Deploys.SingleAsync(x => x.Id == resp.DisenoId);
        Assert.Equal(resp.ProyectoId, d.ProyectoId);
        Assert.Equal("As-is", d.Nombre);
        Assert.Equal(EstadoDeploy.Borrador, d.Estado);
        Assert.Equal(new DateOnly(2026, 12, 4), d.Fecha);
        Assert.Empty(await db.Componentes.Where(x => x.DeployId == d.Id).ToListAsync());

        var lista = (await c.GetFromJsonAsync<ProyectoResumen[]>("/api/proyectos", Json))!;
        var aurora = Assert.Single(lista);
        Assert.Null(aurora.Vigente);
        Assert.Equal(d.Id, Assert.Single(aurora.Abiertos).Id);
    }

    [Fact]
    public async Task CrearProyecto_ComoQA_403()
    {
        var c = await _e.F.ClienteComo(Roles.QA);
        var r = await c.PostAsJsonAsync("/api/proyectos", new { nombre = "X", origen = "Nuevo" });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task CrearDiseno_CopiaMapaVigente()
    {
        var b = await Aurora();
        var diseno = await CrearDiseno(await _e.F.ClienteComo(Roles.Arquitecto), b.Proyecto);

        using var db = _e.F.NuevoDb();
        var comps = await db.Componentes.Where(x => x.DeployId == diseno).ToListAsync();
        Assert.Equal(4, comps.Count);
        Assert.All(comps, c => Assert.Equal(EstadoCambio.Existente, c.EstadoCambio));
        var viejos = new[] { b.Api, b.Endpoint, b.Bd, b.Tabla };
        Assert.All(viejos, v => Assert.Equal(v.Id, comps.Single(c => c.PiezaId == v.PiezaId).BaseId));
        Assert.Equal(comps.Single(c => c.PiezaId == b.Api.PiezaId).Id, comps.Single(c => c.PiezaId == b.Endpoint.PiezaId).ParentId);
        Assert.Equal(comps.Single(c => c.PiezaId == b.Bd.PiezaId).Id, comps.Single(c => c.PiezaId == b.Tabla.PiezaId).ParentId);
        var rel = await db.Relaciones.SingleAsync(x => x.DeployId == diseno);
        Assert.Equal(EstadoCambio.Existente, rel.EstadoCambio);
        Assert.Equal(comps.Single(c => c.PiezaId == b.Endpoint.PiezaId).Id, rel.OrigenId);
        Assert.Equal(comps.Single(c => c.PiezaId == b.Tabla.PiezaId).Id, rel.DestinoId);
    }

    [Fact]
    public async Task CrearDiseno_UsaVersionVigenteDeOtroSistema()
    {
        var b = await Aurora();
        var sini = await _e.Proyecto("Siniestros");
        var ds = await _e.Deploy(sini, EstadoDeploy.Desplegado, T.AddHours(1));
        var api2 = await _e.Componente(ds, "api", "polizas-api", pieza: b.Api.PiezaId, baseId: b.Api.Id, estado: EstadoCambio.Existente);
        await _e.Componente(ds, "endpoint", "/polizas/{id}/v2", parent: api2.Id, pieza: b.Endpoint.PiezaId, baseId: b.Endpoint.Id, estado: EstadoCambio.Modificado);

        var diseno = await CrearDiseno(await _e.F.ClienteComo(Roles.Arquitecto), b.Proyecto);

        using var db = _e.F.NuevoDb();
        var comps = await db.Componentes.Where(x => x.DeployId == diseno).ToListAsync();
        var ep = comps.Single(c => c.PiezaId == b.Endpoint.PiezaId);
        Assert.Equal("/polizas/{id}/v2", ep.Nombre);
        Assert.Equal(comps.Single(c => c.PiezaId == b.Api.PiezaId).Id, ep.ParentId);
        Assert.All(comps, c => Assert.Equal(diseno, c.DeployId));
    }

    [Fact]
    public async Task CrearDiseno_NoPierdePasosDeVersionAjena()
    {
        var b = await Aurora();
        // Siniestros usa GET /polizas/{id} de AURORA y despliega.
        var sini = await _e.Proyecto("Siniestros");
        var ds = await _e.Deploy(sini, EstadoDeploy.Desplegado, T.AddHours(1));
        var api = await _e.Componente(ds, "api", "polizas-api", pieza: b.Api.PiezaId, baseId: b.Api.Id, estado: EstadoCambio.Existente);
        var ep = await _e.Componente(ds, "endpoint", "/polizas/{id}", parent: api.Id, pieza: b.Endpoint.PiezaId, baseId: b.Endpoint.Id, estado: EstadoCambio.Existente);
        var bd = await _e.Componente(ds, "db", "aurora-db", pieza: b.Bd.PiezaId, baseId: b.Bd.Id, estado: EstadoCambio.Existente);
        var tabla = await _e.Componente(ds, "tabla", "POLIZA", parent: bd.Id, pieza: b.Tabla.PiezaId, baseId: b.Tabla.Id, estado: EstadoCambio.Existente);
        await _e.Relacion(ds, ep.Id, tabla.Id, "datos", estado: EstadoCambio.Existente);
        // Después AURORA le agrega al endpoint un paso hacia una tabla nueva y despliega.
        var d2 = await _e.Deploy(b.Proyecto, EstadoDeploy.Desplegado, T.AddHours(2));
        var api2 = await _e.Componente(d2, "api", "polizas-api", pieza: b.Api.PiezaId, baseId: api.Id, estado: EstadoCambio.Existente);
        var ep2 = await _e.Componente(d2, "endpoint", "/polizas/{id}", parent: api2.Id, pieza: b.Endpoint.PiezaId, baseId: ep.Id, estado: EstadoCambio.Existente);
        var bd2 = await _e.Componente(d2, "db", "aurora-db", pieza: b.Bd.PiezaId, baseId: bd.Id, estado: EstadoCambio.Existente);
        var tabla2 = await _e.Componente(d2, "tabla", "POLIZA", parent: bd2.Id, pieza: b.Tabla.PiezaId, baseId: tabla.Id, estado: EstadoCambio.Existente);
        var y = await _e.Componente(d2, "tabla", "TABLA_Y", parent: bd2.Id);
        await _e.Relacion(d2, ep2.Id, tabla2.Id, "datos", estado: EstadoCambio.Existente);
        await _e.Relacion(d2, ep2.Id, y.Id, "datos", orden: 2);

        var diseno = await CrearDiseno(await _e.F.ClienteComo(Roles.Arquitecto), sini);

        using var db = _e.F.NuevoDb();
        var comps = await db.Componentes.Where(x => x.DeployId == diseno).ToListAsync();
        var tablaY = comps.Single(c => c.PiezaId == y.PiezaId);
        Assert.Equal(comps.Single(c => c.PiezaId == b.Bd.PiezaId).Id, tablaY.ParentId);
        var epS = comps.Single(c => c.PiezaId == b.Endpoint.PiezaId);
        Assert.Equal(2, await db.Relaciones.CountAsync(r => r.DeployId == diseno && r.OrigenId == epS.Id));
    }

    [Fact]
    public async Task CrearDiseno_CopiaVistasRemapeadas()
    {
        var b = await Aurora();
        using (var db0 = _e.F.NuevoDb(_e.Editor))
        {
            db0.Vistas.Add(new Vista { Id = Guid.NewGuid(), DeployId = b.Deploy, Layout = new JsonObject { ["nodos"] = new JsonObject { [b.Api.Id.ToString()] = new JsonObject { ["x"] = 10, ["y"] = 20 } } } });
            await db0.SaveChangesAsync();
        }

        var diseno = await CrearDiseno(await _e.F.ClienteComo(Roles.Arquitecto), b.Proyecto);

        using var db = _e.F.NuevoDb();
        var nuevo = await db.Componentes.SingleAsync(x => x.DeployId == diseno && x.PiezaId == b.Api.PiezaId);
        var vista = await db.Vistas.SingleAsync(x => x.DeployId == diseno);
        Assert.Null(vista.ComponenteId);
        var nodo = vista.Layout["nodos"]![nuevo.Id.ToString()]!;
        Assert.Equal(10, nodo["x"]!.GetValue<int>());
        Assert.Equal(20, nodo["y"]!.GetValue<int>());
        Assert.Null(vista.Layout["nodos"]![b.Api.Id.ToString()]);
    }

    [Fact]
    public async Task CrearDiseno_ProyectoInexistente_404()
    {
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PostAsJsonAsync($"/api/proyectos/{Guid.NewGuid()}/disenos", new { nombre = "X" });
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task GetDiseno_IncluyePendientesYDesactualizado()
    {
        var p = await _e.Proyecto("AURORA");
        var d = await _e.Deploy(p, EstadoDeploy.Borrador);
        var api = await _e.Componente(d, "api", "polizas-api");
        var c = await _e.F.ClienteComo(Roles.QA);

        var det = (await c.GetFromJsonAsync<DisenoDetalle>($"/api/deploys/{d}", Json))!;

        Assert.Contains("framework", det.Pendientes[api.Id]);
        Assert.False(det.Desactualizado);
        Assert.Equal(d, det.Deploy.Id);
        var dto = Assert.Single(det.Componentes);
        Assert.Equal("AURORA", dto.ProyectoDueno.Nombre);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/deploys/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task PatchDeploy_CodigoRepetido_409()
    {
        var p = await _e.Proyecto("AURORA");
        await _e.Deploy(p, EstadoDeploy.Borrador, codigo: "DEPLOY-0001");
        var d2 = await _e.Deploy(p, EstadoDeploy.Borrador);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);

        var r = await c.PatchAsJsonAsync($"/api/deploys/{d2}", new { codigo = "DEPLOY-0001" });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);

        var ok = await c.PatchAsJsonAsync($"/api/deploys/{d2}", new { codigo = "DEPLOY-0002", objetivo = "Meta" });
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        using var db = _e.F.NuevoDb();
        var dep = await db.Deploys.SingleAsync(x => x.Id == d2);
        Assert.Equal(("DEPLOY-0002", "Meta"), (dep.Codigo, dep.Objetivo));
    }
}
