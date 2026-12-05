using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Negocio.Impacto;
using ArqApp.Tests.Infra;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class ImpactoTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    private async Task<T> Get<T>(string url)
    {
        var r = await (await _e.F.ClienteComo(Roles.Lector)).GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private Task<ObtenerDependientes.Dependiente[]> Dependientes(Guid pieza, string extra = "") => Get<ObtenerDependientes.Dependiente[]>($"/api/piezas/{pieza}/dependientes{extra}");

    [Fact]
    public async Task Dependientes_AgregaAlAncestroYAgrupaPorSistema()
    {
        var pol = await _e.Deploy(await _e.Proyecto("Polizas"), EstadoDeploy.Desplegado, T0);
        var api = await _e.Componente(pol, "servicio", "polizas-api", estado: EstadoCambio.Existente);
        var ep = await _e.Componente(pol, "endpoint", "ObtienePoliza", api.Id, estado: EstadoCambio.Existente);
        var ins = await _e.Deploy(await _e.Proyecto("Inspecciones"), EstadoDeploy.Desplegado, T0);
        var web = await _e.Componente(ins, "app", "inspecciones-web", estado: EstadoCambio.Existente);
        var pag = await _e.Componente(ins, "pagina", "Pagina", web.Id, estado: EstadoCambio.Existente);
        var sin = await _e.Deploy(await _e.Proyecto("Siniestros"), EstadoDeploy.Desplegado, T0);
        var sapi = await _e.Componente(sin, "servicio", "siniestros-api", estado: EstadoCambio.Existente);
        var x = await _e.Componente(sin, "endpoint", "X", sapi.Id, estado: EstadoCambio.Existente);
        await _e.Relacion(ins, pag.Id, ep.Id);
        await _e.Relacion(sin, x.Id, ep.Id);
        // Una relación interna de polizas-api no cuenta.
        var otro = await _e.Componente(pol, "endpoint", "Otro", api.Id, estado: EstadoCambio.Existente);
        await _e.Relacion(pol, otro.Id, ep.Id);

        var r = await Dependientes(api.PiezaId);
        Assert.Equal(["inspecciones-web", "siniestros-api"], r.Select(d => d.Nombre).Order().ToArray());
        Assert.Equal("Inspecciones", r.Single(d => d.Nombre == "inspecciones-web").Proyecto);
        Assert.Equal("Siniestros", r.Single(d => d.Nombre == "siniestros-api").Proyecto);
        Assert.All(r, d => { Assert.Equal(["rest"], d.Tipos); Assert.Equal(1, d.Nivel); });
    }

    [Fact]
    public async Task Dependientes_Transitivo_Niveles()
    {
        var d = await _e.Deploy(await _e.Proyecto("P"), EstadoDeploy.Desplegado, T0);
        var a = await _e.Componente(d, "servicio", "A", estado: EstadoCambio.Existente);
        var b = await _e.Componente(d, "servicio", "B", estado: EstadoCambio.Existente);
        var c = await _e.Componente(d, "servicio", "C", estado: EstadoCambio.Existente);
        await _e.Relacion(d, a.Id, b.Id);
        await _e.Relacion(d, b.Id, c.Id);
        await _e.Relacion(d, c.Id, a.Id); // ciclo

        var directos = await Dependientes(c.PiezaId);
        Assert.Equal("B", Assert.Single(directos).Nombre);
        var todos = await Dependientes(c.PiezaId, "?transitivo=true");
        Assert.Equal([("B", 1), ("A", 2)], todos.Select(x => (x.Nombre, x.Nivel)).ToArray());
    }

    [Fact]
    public async Task Dependientes_ExcluyeRetiradasYBajas()
    {
        var d = await _e.Deploy(await _e.Proyecto("P"), EstadoDeploy.Desplegado, T0);
        var destino = await _e.Componente(d, "servicio", "Destino", estado: EstadoCambio.Existente);
        var ok = await _e.Componente(d, "servicio", "Ok", estado: EstadoCambio.Existente);
        var retirada = await _e.Componente(d, "servicio", "Retirada", estado: EstadoCambio.Existente);
        var baja = await _e.Componente(d, "servicio", "ConBaja", estado: EstadoCambio.Existente);
        await _e.Relacion(d, ok.Id, destino.Id);
        await _e.Relacion(d, retirada.Id, destino.Id);
        var rb = await _e.Relacion(d, baja.Id, destino.Id);
        using (var db = _e.F.NuevoDb(_e.Editor))
        {
            db.Relaciones.Single(r => r.Id == rb.Id).EstadoCambio = EstadoCambio.Baja;
            await db.SaveChangesAsync();
        }
        // Un deploy posterior da de baja a "Retirada".
        var d2 = await _e.Deploy(await _e.Proyecto("Q"), EstadoDeploy.Desplegado, T0.AddDays(1));
        await _e.Componente(d2, "servicio", "Retirada", pieza: retirada.PiezaId, baseId: retirada.Id, estado: EstadoCambio.Baja);

        Assert.Equal("Ok", Assert.Single(await Dependientes(destino.PiezaId)).Nombre);
    }

    [Fact]
    public async Task Dependientes_ConDeploy_UsaElGrafoDelDiseno()
    {
        var baseD = await _e.Deploy(await _e.Proyecto("P"), EstadoDeploy.Desplegado, T0);
        var destino = await _e.Componente(baseD, "servicio", "Destino", estado: EstadoCambio.Existente);
        var dis = await _e.Deploy(await _e.Proyecto("Q"), EstadoDeploy.Borrador);
        var dd = await _e.Componente(dis, "servicio", "Destino", pieza: destino.PiezaId, baseId: destino.Id, estado: EstadoCambio.Existente);
        var nuevo = await _e.Componente(dis, "servicio", "Nuevo");
        await _e.Relacion(dis, nuevo.Id, dd.Id);

        Assert.Empty(await Dependientes(destino.PiezaId));
        Assert.Equal("Nuevo", Assert.Single(await Dependientes(destino.PiezaId, $"?deploy={dis}")).Nombre);
        var r = await (await _e.F.ClienteComo(Roles.Lector)).GetAsync($"/api/piezas/{Guid.NewGuid()}/dependientes");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Host_BuscaSinMayusculas()
    {
        var d = await _e.Deploy(await _e.Proyecto("P"), EstadoDeploy.Desplegado, T0);
        var s = await _e.Componente(d, "servicio", "svc", estado: EstadoCambio.Existente, props: new JsonObject { ["host"] = "Api.Andina.DEMO" });
        await _e.Componente(d, "servicio", "otro", estado: EstadoCambio.Existente, props: new JsonObject { ["host"] = "otro.andina.demo" });
        var r = await Get<PiezaCatalogo[]>("/api/catalogo/host/api.andina.demo");
        var p = Assert.Single(r);
        Assert.Equal(s.PiezaId, p.PiezaId);
        Assert.Equal("P", p.ProyectoDueno.Nombre);
    }

    [Fact]
    public async Task Historia_ListaTodosLosDeploys_YEstados()
    {
        var d1 = await _e.Deploy(await _e.Proyecto("A"), EstadoDeploy.Desplegado, T0, "DEPLOY-1");
        var c1 = await _e.Componente(d1, "servicio", "svc", estado: EstadoCambio.Nuevo);
        var d2 = await _e.Deploy(await _e.Proyecto("B"), EstadoDeploy.Desplegado, T0.AddDays(2), "DEPLOY-2");
        var c2 = await _e.Componente(d2, "servicio", "svc", pieza: c1.PiezaId, baseId: c1.Id, estado: EstadoCambio.Modificado);
        var d3 = await _e.Deploy(await _e.Proyecto("C"), EstadoDeploy.Borrador, codigo: "DEPLOY-3");
        await _e.Componente(d3, "servicio", "svc", pieza: c1.PiezaId, baseId: c2.Id, estado: EstadoCambio.Baja);

        var h = await Get<ObtenerHistoria.PasoHistoria[]>($"/api/piezas/{c1.PiezaId}/historia");
        Assert.Equal([("DEPLOY-1", "A", EstadoCambio.Nuevo), ("DEPLOY-2", "B", EstadoCambio.Modificado), ("DEPLOY-3", "C", EstadoCambio.Baja)],
            h.Select(x => (x.Codigo!, x.Proyecto, x.EstadoCambio)).ToArray());
        Assert.Equal(EstadoDeploy.Borrador, h[2].EstadoDeploy);
        var r = await (await _e.F.ClienteComo(Roles.Lector)).GetAsync($"/api/piezas/{Guid.NewGuid()}/historia");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }
}
