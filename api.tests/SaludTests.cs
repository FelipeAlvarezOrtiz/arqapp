using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ArqApp.Tests;

public class SaludTests(WebApplicationFactory<Program> f) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Salud_DevuelveOk()
    {
        var r = await f.CreateClient().GetFromJsonAsync<JsonObject>("/api/salud");
        Assert.Equal("ok", (string?)r!["estado"]);
    }
}
