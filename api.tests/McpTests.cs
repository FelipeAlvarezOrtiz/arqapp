using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Mcp;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace ArqApp.Tests;

/// El servidor MCP de punta a punta: token creado por la API, cliente MCP real con Bearer contra /mcp.
[Collection("api")]
public sealed class McpTests(PostgresFixture pg) : IDisposable
{
    private readonly ApiFactory _f = new(pg);

    public void Dispose() => _f.Dispose();

    /// Inicia sesión con ese rol y crea un token MCP; devuelve el cliente con cookie y el token en claro.
    private async Task<(HttpClient web, TokenCreado token)> Token(string rol, int? dias = null)
    {
        var web = await _f.ClienteComo(rol);
        var r = await web.PostAsJsonAsync("/api/tokens-mcp", new NuevoToken("pruebas", dias));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (web, (await r.Content.ReadFromJsonAsync<TokenCreado>())!);
    }

    private HttpClient Bearer(string token)
    {
        var c = _f.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private async Task<McpClient> Mcp(string token) =>
        await McpClient.CreateAsync(new HttpClientTransport(new() { Endpoint = new Uri("https://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, Bearer(token)));

    private static string Texto(CallToolResult r) => string.Concat(r.Content.OfType<TextContentBlock>().Select(t => t.Text));

    private Task<HttpResponseMessage> PostMcp(HttpClient c) =>
        c.PostAsync("/mcp", new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", MediaTypeHeaderValue.Parse("application/json")));

    [Fact]
    public async Task Token_SeGuardaSoloElHash()
    {
        var (_, t) = await Token(Roles.Dev);

        Assert.StartsWith("arq_", t.Token);
        Assert.Equal(_f.Reloj.GetUtcNow().AddDays(90), t.ExpiraEn);
        using var db = _f.NuevoDb();
        var guardado = await db.TokensMcp.SingleAsync();
        Assert.Equal(TokenMcpHash.Hash(t.Token), guardado.Hash);
        Assert.NotEqual(t.Token, guardado.Hash);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("x", 0)]
    [InlineData("x", 366)]
    public async Task Token_Invalido_400(string nombre, int? dias)
    {
        var web = await _f.ClienteComo(Roles.Arquitecto);
        var r = await web.PostAsJsonAsync("/api/tokens-mcp", new NuevoToken(nombre, dias));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Tokens_CadaUnoVeYRevocaSoloLosSuyos()
    {
        var (ana, tAna) = await Token(Roles.Dev);
        var (beto, _) = await Token(Roles.Dev);

        Assert.Single((await ana.GetFromJsonAsync<List<TokenResumen>>("/api/tokens-mcp"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await beto.DeleteAsync($"/api/tokens-mcp/{tAna.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.DeleteAsync($"/api/tokens-mcp/{tAna.Id}")).StatusCode);
    }

    [Fact]
    public async Task Mcp_SinToken_ConTokenFalso_O_ConCookie_401()
    {
        var (web, _) = await Token(Roles.Dev);

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostMcp(_f.ClienteSinCsrf())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostMcp(Bearer("arq_falso"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostMcp(web)).StatusCode); // la cookie de sesión no sirve en /mcp
    }

    [Fact]
    public async Task Mcp_TokenRevocado_O_Vencido_401()
    {
        var (web, revocado) = await Token(Roles.Dev);
        var (_, vence) = await Token(Roles.Dev, dias: 1);
        await web.DeleteAsync($"/api/tokens-mcp/{revocado.Id}");
        _f.Reloj.Advance(TimeSpan.FromDays(2));

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostMcp(Bearer(revocado.Token))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostMcp(Bearer(vence.Token))).StatusCode);
    }

    [Fact]
    public async Task Mcp_ExponeLasHerramientasYElPrompt()
    {
        var (_, t) = await Token(Roles.QA);
        await using var mcp = await Mcp(t.Token);

        var nombres = (await mcp.ListToolsAsync()).Select(x => x.Name).Order();
        Assert.Equal(["buscar_catalogo", "cargar_lote", "catalogo_tipos", "crear_diseno", "crear_proyecto", "leer_wiki", "listar_componentes", "listar_proyectos", "listar_wiki"], nombres);
        Assert.Contains(await mcp.ListPromptsAsync(), p => p.Name == "cargar-asis");
    }

    [Fact]
    public async Task Mcp_RecetaCargarAsis_PideSoloLosDtoDeLaFirma()
    {
        var (_, t) = await Token(Roles.QA);
        await using var mcp = await Mcp(t.Token);

        var p = await mcp.GetPromptAsync("cargar-asis", new Dictionary<string, object?> { ["proyecto"] = "Andina", ["rutaRepos"] = "samples/andina" });

        var texto = string.Concat(p.Messages.Select(m => m.Content).OfType<TextContentBlock>().Select(b => b.Text));
        Assert.Contains("pieza `dto`", texto);
        Assert.Contains("`props.rol` = \"entrada\" o \"salida\"", texto);
        Assert.Contains("Nada de DTO internos", texto);
    }

    [Fact]
    public async Task Mcp_QA_NoPuedeEscribir()
    {
        var (_, t) = await Token(Roles.QA);
        await using var mcp = await Mcp(t.Token);

        var r = await mcp.CallToolAsync("crear_proyecto", new Dictionary<string, object?> { ["nombre"] = "Andina", ["origen"] = "AsIs" });

        Assert.True(r.IsError);
        Assert.Contains("Tu rol no permite editar.", Texto(r));
        using var db = _f.NuevoDb();
        Assert.Empty(db.Proyectos);
    }

    [Fact]
    public async Task Mcp_Dev_CreaYCarga_FirmadoComoMcp()
    {
        var (_, t) = await Token(Roles.Dev);
        await using var mcp = await Mcp(t.Token);

        var creado = await mcp.CallToolAsync("crear_proyecto", new Dictionary<string, object?> { ["nombre"] = "Andina", ["origen"] = "asis" });
        Assert.True(creado.IsError != true, Texto(creado));
        var disenoId = JsonDocument.Parse(Texto(creado)).RootElement.GetProperty("disenoId").GetGuid();

        var lote = await mcp.CallToolAsync("cargar_lote", new Dictionary<string, object?>
        {
            ["deployId"] = disenoId,
            ["componentes"] = new object[] { new { clave = "api", tipo = "api", nombre = "polizas-api" }, new { clave = "db", tipo = "db", nombre = "emision-db" } },
            ["relaciones"] = new object[] { new { origen = "api", destino = "db" } },
        });
        Assert.True(lote.IsError != true, Texto(lote));

        var leido = await mcp.CallToolAsync("listar_componentes", new Dictionary<string, object?> { ["deployId"] = disenoId });
        Assert.Contains("polizas-api", Texto(leido));

        using var db = _f.NuevoDb();
        var ops = await db.Operaciones.AsNoTracking().Where(o => o.DeployId == disenoId).ToListAsync();
        Assert.NotEmpty(ops);
        var editor = await db.TokensMcp.Select(x => x.UsuarioId).SingleAsync();
        Assert.All(ops, o => Assert.Equal((ViaOperacion.MCP, editor), (o.Via, o.UsuarioId)));
    }

    [Fact]
    public async Task Mcp_ErrorDeNegocio_LlegaComoErrorDeHerramienta()
    {
        var (_, t) = await Token(Roles.Dev);
        await using var mcp = await Mcp(t.Token);

        var origen = await mcp.CallToolAsync("crear_proyecto", new Dictionary<string, object?> { ["nombre"] = "Andina", ["origen"] = "Otro" });
        var lote = await mcp.CallToolAsync("cargar_lote", new Dictionary<string, object?>
        {
            ["deployId"] = Guid.NewGuid(),
            ["componentes"] = new object[] { new { clave = "x", tipo = "api", nombre = "x" } },
        });

        Assert.True(origen.IsError);
        Assert.Contains("El origen debe ser", Texto(origen));
        Assert.True(lote.IsError);
    }
}
