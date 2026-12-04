using System.Net.Http.Json;
using System.Text.Json.Nodes;
using ArqApp.Tests.Infra;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class SaludTests(PostgresFixture pg) : IDisposable
{
    private readonly ApiFactory _f = new(pg);

    public void Dispose() => _f.Dispose();

    [Fact]
    public async Task Salud_DevuelveOk()
    {
        var r = await _f.CreateClient().GetFromJsonAsync<JsonObject>("/api/salud");
        Assert.Equal("ok", (string?)r!["estado"]);
    }
}
