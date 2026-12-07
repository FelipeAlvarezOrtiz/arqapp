using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class CatalogoGlobalTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateTimeOffset Hace = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    private async Task<T> Get<T>(string url)
    {
        var c = await _e.F.ClienteComo(Roles.QA);
        var r = await c.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<(Guid Deploy, Componente Api, Componente Endpoint, Componente Bd, Componente Pck, Componente Fn, Componente Tabla)> Aurora()
    {
        var p = await _e.Proyecto("AURORA");
        var d = await _e.Deploy(p, EstadoDeploy.Desplegado, Hace);
        var api = await _e.Componente(d, "api", "polizas-api", estado: EstadoCambio.Existente);
        var ep = await _e.Componente(d, "endpoint", "/polizas/{id}", api.Id, estado: EstadoCambio.Existente, props: new JsonObject { ["method"] = "GET" });
        var bd = await _e.Componente(d, "bd", "aurora-db", estado: EstadoCambio.Existente);
        var pck = await _e.Componente(d, "package", "PCK_POLIZAS", bd.Id, estado: EstadoCambio.Existente);
        var fn = await _e.Componente(d, "funcion", "FN_OBTIENE", pck.Id, estado: EstadoCambio.Existente);
        var tabla = await _e.Componente(d, "tabla", "TABLA_X", bd.Id, estado: EstadoCambio.Existente);
        return (d, api, ep, bd, pck, fn, tabla);
    }

    [Fact]
    public async Task Buscar_EncuentraEnOtroSistema()
    {
        var m = await Aurora();
        var ep = await _e.Componente(m.Deploy, "endpoint", "ObtienePoliza", m.Api.Id, estado: EstadoCambio.Existente);
        var r = await Get<PiezaCatalogo[]>("/api/catalogo/piezas?texto=obtienepoliza");
        var x = Assert.Single(r);
        Assert.Equal(ep.PiezaId, x.PiezaId);
        Assert.Equal("AURORA", x.ProyectoDueno.Nombre);
        Assert.Equal("vigente", x.Origen);
        Assert.Equal(["polizas-api"], x.Ruta);
    }

    [Fact]
    public async Task Buscar_IncluyeNuevosDeDisenosAbiertos()
    {
        var abierto = await _e.Deploy(await _e.Proyecto("Siniestros"), EstadoDeploy.Borrador, codigo: "DEPLOY-1");
        var n = await _e.Componente(abierto, "api", "siniestros-api");
        var r = await Get<PiezaCatalogo[]>("/api/catalogo/piezas?texto=SINIESTROS&tipo=api");
        var x = Assert.Single(r);
        Assert.Equal(n.PiezaId, x.PiezaId);
        Assert.Equal("diseno", x.Origen);
        Assert.Equal("DEPLOY-1", x.Deploy!.Codigo);
    }

    [Fact]
    public async Task Buscar_ExcluyeRetiradas()
    {
        var m = await Aurora();
        var p = (await _e.Componente(m.Deploy, "api", "vieja-api", estado: EstadoCambio.Existente)).PiezaId;
        var d2 = await _e.Deploy(await Proyecto("AURORA"), EstadoDeploy.Desplegado, Hace.AddDays(1));
        await _e.Componente(d2, "api", "vieja-api", pieza: p, estado: EstadoCambio.Baja);
        Assert.Empty(await Get<PiezaCatalogo[]>("/api/catalogo/piezas?texto=vieja"));
    }

    private async Task<Guid> Proyecto(string nombre)
    {
        using var db = _e.F.NuevoDb();
        return await db.Proyectos.Where(p => p.Nombre == nombre).Select(p => p.Id).SingleAsync();
    }

    [Fact]
    public async Task Duplicados_Normaliza_YDistingueMetodo()
    {
        var m = await Aurora();
        await _e.Componente(m.Deploy, "endpoint", "/polizas", estado: EstadoCambio.Existente, props: new JsonObject { ["method"] = "GET" });
        var otro = await _e.Deploy(await _e.Proyecto("Siniestros"), EstadoDeploy.Borrador);
        var url = $"/api/deploys/{otro}/duplicados?tipo=endpoint&nombre=";
        Assert.Single(await Get<PiezaCatalogo[]>(url + Uri.EscapeDataString("  /POLIZAS ") + "&method=get"));
        Assert.Empty(await Get<PiezaCatalogo[]>(url + Uri.EscapeDataString("  /POLIZAS ") + "&method=POST"));
    }

    [Fact]
    public async Task Duplicados_MismoNombreOtroPadre_NoCuenta()
    {
        var m = await Aurora();
        var otro = await _e.Deploy(await _e.Proyecto("Siniestros"), EstadoDeploy.Borrador);
        var apiOtra = await _e.Componente(otro, "api", "otra-api");
        var url = $"/api/deploys/{otro}/duplicados?tipo=endpoint&nombre={Uri.EscapeDataString("/polizas/{id}")}";
        Assert.Empty(await Get<PiezaCatalogo[]>(url + $"&parentId={apiOtra.Id}"));
        Assert.Single(await Get<PiezaCatalogo[]>(url));
    }

    [Fact]
    public async Task DesdeCatalogo_TraePiezaPadresYDependenciasDirectas()
    {
        var m = await Aurora();
        await _e.Relacion(m.Deploy, m.Endpoint.Id, m.Fn.Id, "datos");
        await _e.Relacion(m.Deploy, m.Fn.Id, m.Tabla.Id, "usa");
        var d = await _e.Deploy(await _e.Proyecto("Inspecciones"), EstadoDeploy.Borrador);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await c.PostAsJsonAsync($"/api/deploys/{d}/desde-catalogo", new { piezaId = m.Endpoint.PiezaId });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var resp = (await r.Content.ReadFromJsonAsync<AgregarDesdeCatalogo.AgregarDesdeCatalogoResponse>(Json))!;

        using var db = _e.F.NuevoDb();
        var comps = await db.Componentes.Where(x => x.DeployId == d).ToListAsync();
        Assert.Equal(new[] { "PCK_POLIZAS", "FN_OBTIENE", "aurora-db", "polizas-api", "/polizas/{id}" }.Order(), comps.Select(x => x.Nombre).Order());
        Assert.Equal(m.Endpoint.PiezaId, comps.Single(x => x.Id == resp.ComponenteId).PiezaId);
        Assert.All(comps, x => Assert.Equal(EstadoCambio.Existente, x.EstadoCambio));
        var fn = comps.Single(x => x.Nombre == "FN_OBTIENE");
        Assert.Equal(comps.Single(x => x.Nombre == "PCK_POLIZAS").Id, fn.ParentId);
        Assert.Equal(1, await db.Relaciones.CountAsync(x => x.DeployId == d));
    }

    [Fact]
    public async Task DesdeCatalogo_YaPresente_409()
    {
        var m = await Aurora();
        var d = await _e.Deploy(await _e.Proyecto("Inspecciones"), EstadoDeploy.Borrador);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var url = $"/api/deploys/{d}/desde-catalogo";
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync(url, new { piezaId = m.Api.PiezaId })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync(url, new { piezaId = m.Api.PiezaId })).StatusCode);
    }

    [Fact]
    public async Task DesdeCatalogo_PadreRetirado_404()
    {
        var m = await Aurora();
        var sini = await _e.Proyecto("Siniestros");
        var ds = await _e.Deploy(sini, EstadoDeploy.Desplegado, Hace.AddHours(1));
        var api = await _e.Componente(ds, "api", "polizas-api", pieza: m.Api.PiezaId, baseId: m.Api.Id, estado: EstadoCambio.Existente);
        var x = await _e.Componente(ds, "endpoint", "/polizas/{id}/siniestros", api.Id);
        var retiro = await _e.Deploy(await DuenoDe(m.Deploy), EstadoDeploy.Desplegado, Hace.AddHours(2));
        await _e.Componente(retiro, "api", "polizas-api", pieza: m.Api.PiezaId, baseId: api.Id, estado: EstadoCambio.Baja);

        var d = await _e.Deploy(await _e.Proyecto("Inspecciones"), EstadoDeploy.Borrador);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsJsonAsync($"/api/deploys/{d}/desde-catalogo", new { piezaId = x.PiezaId })).StatusCode);
        using var db = _e.F.NuevoDb();
        Assert.False(await db.Componentes.AnyAsync(y => y.DeployId == d));
    }

    [Fact]
    public async Task Duplicados_MethodNoTexto_NoFalla()
    {
        var m = await Aurora();
        await _e.Componente(m.Deploy, "endpoint", "/polizas", estado: EstadoCambio.Existente, props: new JsonObject { ["method"] = 5 });
        var otro = await _e.Deploy(await _e.Proyecto("Siniestros"), EstadoDeploy.Borrador);
        Assert.Single(await Get<PiezaCatalogo[]>($"/api/deploys/{otro}/duplicados?tipo=endpoint&nombre=%2Fpolizas"));
    }

    private async Task<Guid> DuenoDe(Guid deploy)
    {
        using var db = _e.F.NuevoDb();
        return await db.Deploys.Where(x => x.Id == deploy).Select(x => x.ProyectoId).SingleAsync();
    }
}
