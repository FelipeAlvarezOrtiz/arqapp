using System.Net.Http.Json;
using System.Text.Json.Nodes;
using ArqApp.Tests.Infra;

namespace ArqApp.Tests;

/// El OpenAPI es el contrato del cliente Angular (plan 4): cada código que un handler puede devolver debe estar declarado.
[Collection("api")]
public sealed class ContratoTests(PostgresFixture pg) : IDisposable
{
    private readonly ApiFactory _f = new(pg);

    public void Dispose() => _f.Dispose();

    [Theory]
    [InlineData("/api/proyectos/{id}/disenos", "post", "400")]
    [InlineData("/api/deploys/{id}", "patch", "400")]
    [InlineData("/api/deploys/{id}/duplicados", "get", "400")]
    public async Task OpenApi_DeclaraCodigos(string ruta, string verbo, string codigo)
    {
        var doc = (await _f.CreateClient().GetFromJsonAsync<JsonObject>("/openapi/v1.json"))!;
        Assert.NotNull(doc["paths"]![ruta]![verbo]!["responses"]![codigo]);
    }

    [Fact]
    public async Task OpenApi_ExponeElDetalleDel422()
    {
        var doc = (await _f.CreateClient().GetFromJsonAsync<JsonObject>("/openapi/v1.json"))!;
        var schemas = doc["components"]!["schemas"]!;
        Assert.NotNull(schemas["BloqueoAprobacion"]);
        var r422 = doc["paths"]!["/api/deploys/{id}/estado"]!["post"]!["responses"]!["422"]!.ToJsonString();
        Assert.Contains("ProblemaAprobacion", r422);
    }
}
