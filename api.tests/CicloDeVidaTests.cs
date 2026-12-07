using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class CicloDeVidaTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    private Task<HttpResponseMessage> Estado(HttpClient c, Guid d, string estado) => c.PostAsJsonAsync($"/api/deploys/{d}/estado", new { estado });

    private async Task<Guid> Diseno(EstadoDeploy estado, string? codigo = "DEPLOY-1", DateTimeOffset? desplegadoEn = null) =>
        await _e.Deploy(await _e.Proyecto("AURORA"), estado, desplegadoEn, codigo);

    private static JsonObject Completo => new() { ["framework"] = "Angular", ["repo"] = "org/web" };

    private async Task<EstadoDeploy> EstadoDe(Guid d)
    {
        using var db = _e.F.NuevoDb();
        return await db.Deploys.Where(x => x.Id == d).Select(x => x.Estado).SingleAsync();
    }

    private async Task<HttpClient> ClienteDe(Guid usuario)
    {
        string email;
        using (var db = _e.F.NuevoDb()) email = db.Users.Single(u => u.Id == usuario).Email!;
        var c = _e.F.ClienteSinCsrf();
        c.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.Header, "1");
        (await c.PostAsJsonAsync("/api/auth/login", new { email, password = ApiFactory.Clave })).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Aprobar_SinCodigo_422()
    {
        var d = await Diseno(EstadoDeploy.EnRevision, codigo: null);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await Estado(c, d, "Aprobado");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.True((await r.Content.ReadFromJsonAsync<JsonNode>())!["detalle"]!["sinCodigo"]!.GetValue<bool>());
        Assert.Equal(EstadoDeploy.EnRevision, await EstadoDe(d));
    }

    [Fact]
    public async Task Aprobar_ConPendientes_422_ListaCampos()
    {
        var d = await Diseno(EstadoDeploy.EnRevision);
        var web = await _e.Componente(d, "web", "aurora-web", props: new() { ["framework"] = "Angular" });
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await Estado(c, d, "Aprobado");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        var det = (await r.Content.ReadFromJsonAsync<JsonNode>())!["detalle"]!;
        Assert.False(det["sinCodigo"]!.GetValue<bool>());
        Assert.Equal(["repo"], det["pendientes"]![web.Id.ToString()]!.AsArray().Select(x => (string)x!));
    }

    [Fact]
    public async Task Aprobar_Completo_204()
    {
        var d = await Diseno(EstadoDeploy.EnRevision);
        await _e.Componente(d, "web", "aurora-web", props: Completo);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.NoContent, (await Estado(c, d, "Aprobado")).StatusCode);
        Assert.Equal(EstadoDeploy.Aprobado, await EstadoDe(d));
    }

    [Fact]
    public async Task Reabrir_AprobadoABorrador_204()
    {
        var d = await Diseno(EstadoDeploy.Aprobado);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.NoContent, (await Estado(c, d, "Borrador")).StatusCode);
        Assert.Equal(EstadoDeploy.Borrador, await EstadoDe(d));
    }

    [Fact]
    public async Task Desplegar_Desactualizado_409()
    {
        var p = await _e.Proyecto("AURORA");
        var anterior = await _e.Deploy(p, EstadoDeploy.Desplegado, _e.F.Reloj.GetUtcNow().AddDays(-1));
        await _e.Componente(anterior, "api", "polizas-api"); // pieza del mapa que el diseño no tiene
        var d = await _e.Deploy(p, EstadoDeploy.EnImplementacion, codigo: "DEPLOY-2");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        var r = await Estado(c, d, "Desplegado");
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(EstadoDeploy.EnImplementacion, await EstadoDe(d));
    }

    [Fact]
    public async Task Desplegar_FijaDesplegadoEn()
    {
        var d = await Diseno(EstadoDeploy.EnImplementacion);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.NoContent, (await Estado(c, d, "Desplegado")).StatusCode);
        using var db = _e.F.NuevoDb();
        var x = await db.Deploys.SingleAsync(y => y.Id == d);
        Assert.Equal(EstadoDeploy.Desplegado, x.Estado);
        Assert.Equal(_e.F.Reloj.GetUtcNow(), x.DesplegadoEn);
    }

    [Theory]
    [InlineData("Borrador")]
    [InlineData("EnRevision")]
    [InlineData("Aprobado")]
    [InlineData("EnImplementacion")]
    public async Task Desplegado_NoAdmiteTransiciones(string destino)
    {
        var d = await Diseno(EstadoDeploy.Desplegado, desplegadoEn: _e.F.Reloj.GetUtcNow());
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        Assert.Equal(HttpStatusCode.Conflict, (await Estado(c, d, destino)).StatusCode);
        Assert.Equal(EstadoDeploy.Desplegado, await EstadoDe(d));
    }

    [Fact]
    public async Task Transicion_Invalida_409()
    {
        var d = await Diseno(EstadoDeploy.Borrador);
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        // Borrador → Desplegado ya no sirve de ejemplo: el as-is sin nada desplegado se confirma directo.
        Assert.Equal(HttpStatusCode.Conflict, (await Estado(c, d, "Aprobado")).StatusCode);
    }

    [Fact]
    public async Task Deshacer_Http_DevuelveRechazoConNombre()
    {
        var d = await Diseno(EstadoDeploy.Borrador);
        var comp = await _e.Componente(d, "api", "a");
        async Task Renombrar(Guid u, string n)
        {
            using var db = _e.F.NuevoDb(u);
            (await db.Componentes.SingleAsync(x => x.Id == comp.Id)).Nombre = n;
            await db.SaveChangesAsync();
        }
        await Renombrar(_e.Editor, "de-ana");
        await Renombrar(_e.Editor2, "de-beto");
        var c = await ClienteDe(_e.Editor);
        var r = await c.PostAsync($"/api/deploys/{d}/deshacer", null);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("Beto", (await r.Content.ReadFromJsonAsync<JsonNode>())!["detalle"]!["bloqueadoPor"]!.GetValue<string>());
    }

    [Fact]
    public async Task Rehacer_Http_TrasDeshacer_200()
    {
        var d = await Diseno(EstadoDeploy.Borrador);
        var comp = await _e.Componente(d, "api", "a");
        using (var db = _e.F.NuevoDb(_e.Editor))
        {
            (await db.Componentes.SingleAsync(x => x.Id == comp.Id)).Nombre = "b";
            await db.SaveChangesAsync();
        }
        var c = await ClienteDe(_e.Editor);
        var r1 = await c.PostAsync($"/api/deploys/{d}/deshacer", null);
        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        var r2 = await c.PostAsync($"/api/deploys/{d}/rehacer", null);
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        Assert.Equal("Hecho", (await r2.Content.ReadFromJsonAsync<JsonNode>())!["estado"]!.GetValue<string>());
        using var db2 = _e.F.NuevoDb();
        Assert.Equal("b", (await db2.Componentes.SingleAsync(x => x.Id == comp.Id)).Nombre);
    }

    [Fact]
    public async Task Deshacer_QA_403()
    {
        var d = await Diseno(EstadoDeploy.Borrador);
        var c = await _e.F.ClienteComo(Roles.QA);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync($"/api/deploys/{d}/deshacer", null)).StatusCode);
    }

    [Fact]
    public async Task Deshacer_Reabrir_SeRechaza()
    {
        var d = await Diseno(EstadoDeploy.Aprobado);
        var c = await ClienteDe(_e.Editor);
        Assert.Equal(HttpStatusCode.NoContent, (await Estado(c, d, "Borrador")).StatusCode);
        var r = await c.PostAsync($"/api/deploys/{d}/deshacer", null);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("ciclo de vida", (await r.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!.GetValue<string>());
        Assert.Equal(EstadoDeploy.Borrador, await EstadoDe(d));
    }
}
