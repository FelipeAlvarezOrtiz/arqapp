using System.Net;
using System.Text.Json.Nodes;
using ArqApp.Auth;
using ArqApp.Catalogo;
using ArqApp.Tests.Infra;
using Microsoft.Extensions.DependencyInjection;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class CatalogoTests(PostgresFixture pg) : IDisposable
{
    private readonly ApiFactory _f = new(pg);

    public void Dispose() => _f.Dispose();

    private CatalogoTipos Cat => _f.Services.GetRequiredService<CatalogoTipos>();

    [Fact]
    public void TodosLosHijos_SonTiposDefinidos()
    {
        var c = Cat;
        var referidos = c.HijosPermitidos(null).Concat(c.Tipos.SelectMany(t => c.HijosPermitidos(t)));
        Assert.All(referidos, t => Assert.True(c.Existe(t), $"'{t}' no está definido"));
    }

    [Fact]
    public void Pendientes_ApiVacia() =>
        Assert.Equal(["framework", "repo"], Cat.Pendientes("api", "polizas-api", []));

    [Fact]
    public void Pendientes_MotorNoTexto_NoFalla() =>
        Assert.DoesNotContain("sid", Cat.Pendientes("db", "aurora-db", new JsonObject { ["motor"] = 5 }));

    [Fact]
    public void Pendientes_BdOracle()
    {
        var p = Cat.Pendientes("db", "aurora-db", new JsonObject { ["motor"] = "Oracle" });
        Assert.Contains("host", p);
        Assert.Contains("sid", p);
        Assert.Contains("esquema", p);
        Assert.DoesNotContain("motor", p);
    }

    [Fact]
    public void Pendientes_NombreVacio() =>
        Assert.Equal(["nombre"], Cat.Pendientes("endpoint", " ", new JsonObject { ["method"] = "GET" }));

    [Fact]
    public void Pendientes_CampoSoloEspacios_CuentaComoVacio() =>
        Assert.Contains("repo", Cat.Pendientes("api", "x", new JsonObject { ["framework"] = ".NET 11", ["repo"] = "  " }));

    [Fact]
    public void HijosPermitidos_Raiz_IncluyeApiYDb()
    {
        var raiz = Cat.HijosPermitidos(null);
        Assert.Contains("api", raiz);
        Assert.Contains("db", raiz);
        Assert.True(Cat.EsContenedor("db"));
        Assert.False(Cat.EsContenedor("tabla"));
    }

    [Fact]
    public void ApiYWeb_TienenCampoHost()
    {
        Assert.DoesNotContain("host", Cat.Pendientes("api", "x", [])); // existe pero no es obligatorio
        Assert.Contains(Cat.Campos("api", []), c => c.Clave == "host");
        Assert.Contains(Cat.Campos("web", []), c => c.Clave == "host");
    }

    [Fact]
    public async Task GetCatalogo_SinSesion_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.ClienteSinCsrf().GetAsync("/api/catalogo")).StatusCode);

    [Fact]
    public async Task GetCatalogo_ComoLector_200()
    {
        var c = await _f.ClienteComo(Roles.Lector);
        var json = JsonNode.Parse(await c.GetStringAsync("/api/catalogo"))!;
        Assert.Equal("API", (string?)json["tipos"]!["api"]!["etiqueta"]);
    }
}
