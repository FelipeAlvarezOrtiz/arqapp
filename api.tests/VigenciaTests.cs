using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using ArqApp.Tests.Infra;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class VigenciaTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);
    private static readonly DateTimeOffset T = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    private Vigencia Vig() => _e.F.Request().GetRequiredService<Vigencia>();

    [Theory]
    [InlineData("endpoint", "tabla", "datos")]
    [InlineData("pagina", "endpoint", "rest")]
    [InlineData("tabla", "tabla", "fk")]
    [InlineData("cola", "job", "consume")]
    [InlineData("endpoint", "cola", "publica")]
    [InlineData("job", "plantilla", "correo")]
    [InlineData("servicio", "repositorio", "usa")]
    public void Inferir_PortaKindFor(string a, string b, string esperado) => Assert.Equal(esperado, TipoRelacion.Inferir(a, b));

    [Fact]
    public void Normalizar_Endpoint()
    {
        Assert.Equal("GET /polizas/{id}", Normalizar.Nombre("endpoint", "  /Polizas/{id} ", new JsonObject { ["method"] = "get" }));
        Assert.Equal("poliza hist", Normalizar.Nombre("tabla", "  POLIZA   HIST ", []));
    }

    [Fact]
    public async Task VersionVigente_EsLaDelUltimoDesplegado_DeCualquierProyecto()
    {
        var aurora = await _e.Proyecto("AURORA");
        var sini = await _e.Proyecto("Siniestros");
        var d1 = await _e.Deploy(aurora, EstadoDeploy.Desplegado, T);
        var d2 = await _e.Deploy(sini, EstadoDeploy.Desplegado, T.AddHours(1));
        var borrador = await _e.Deploy(aurora, EstadoDeploy.Borrador);
        var x1 = await _e.Componente(d1, "api", "X");
        var x2 = await _e.Componente(d2, "api", "X", pieza: x1.PiezaId, baseId: x1.Id, estado: EstadoCambio.Modificado);
        await _e.Componente(borrador, "api", "X", pieza: x1.PiezaId, baseId: x2.Id);

        Assert.Equal(x2.Id, (await Vig().VersionVigenteAsync(x1.PiezaId))!.Id);
    }

    [Fact]
    public async Task MapaVigente_ExcluyeBajasYRetiradas()
    {
        var aurora = await _e.Proyecto("AURORA");
        var sini = await _e.Proyecto("Siniestros");
        var d1 = await _e.Deploy(aurora, EstadoDeploy.Desplegado, T);
        var a = await _e.Componente(d1, "api", "A", estado: EstadoCambio.Existente);
        await _e.Componente(d1, "api", "B", estado: EstadoCambio.Baja);
        var c = await _e.Componente(d1, "api", "C", estado: EstadoCambio.Existente);
        var d2 = await _e.Deploy(sini, EstadoDeploy.Desplegado, T.AddHours(1));
        await _e.Componente(d2, "api", "C", pieza: c.PiezaId, baseId: c.Id, estado: EstadoCambio.Baja);

        var mapa = await Vig().MapaVigenteAsync(aurora);
        Assert.Equal([a.Id], mapa.Select(x => x.Id));
    }

    [Fact]
    public async Task MapaVigente_SinDesplegados_Vacio()
    {
        var aurora = await _e.Proyecto("AURORA");
        await _e.Deploy(aurora, EstadoDeploy.Borrador);
        Assert.Empty(await Vig().MapaVigenteAsync(aurora));
    }

    [Fact]
    public async Task Desactualizado_PorBaseVieja()
    {
        var aurora = await _e.Proyecto("AURORA");
        var d1 = await _e.Deploy(aurora, EstadoDeploy.Desplegado, T);
        var x1 = await _e.Componente(d1, "api", "X", estado: EstadoCambio.Existente);
        var diseno = await _e.Deploy(aurora, EstadoDeploy.Borrador);
        await _e.Componente(diseno, "api", "X", pieza: x1.PiezaId, baseId: x1.Id, estado: EstadoCambio.Existente);
        var d2 = await _e.Deploy(aurora, EstadoDeploy.Desplegado, T.AddHours(1));
        await _e.Componente(d2, "api", "X", pieza: x1.PiezaId, baseId: x1.Id, estado: EstadoCambio.Modificado);

        Assert.True(await Vig().DesactualizadoAsync(diseno));
    }

    [Fact]
    public async Task Desactualizado_PorPiezaNuevaEnElMapa()
    {
        var aurora = await _e.Proyecto("AURORA");
        var d1 = await _e.Deploy(aurora, EstadoDeploy.Desplegado, T);
        var a1 = await _e.Componente(d1, "api", "A", estado: EstadoCambio.Existente);
        var diseno = await _e.Deploy(aurora, EstadoDeploy.Borrador);
        await _e.Componente(diseno, "api", "A", pieza: a1.PiezaId, baseId: a1.Id, estado: EstadoCambio.Existente);
        Assert.False(await Vig().DesactualizadoAsync(diseno));

        var d3 = await _e.Deploy(aurora, EstadoDeploy.Desplegado, T.AddHours(2));
        await _e.Componente(d3, "api", "Y");

        Assert.True(await Vig().DesactualizadoAsync(diseno));
    }

    [Fact]
    public async Task Desactualizado_AlDia_False()
    {
        var aurora = await _e.Proyecto("AURORA");
        var d1 = await _e.Deploy(aurora, EstadoDeploy.Desplegado, T);
        var x1 = await _e.Componente(d1, "api", "X", estado: EstadoCambio.Existente);
        var diseno = await _e.Deploy(aurora, EstadoDeploy.Borrador);
        await _e.Componente(diseno, "api", "X", pieza: x1.PiezaId, baseId: x1.Id, estado: EstadoCambio.Existente);
        await _e.Componente(diseno, "api", "Nueva");

        Assert.False(await Vig().DesactualizadoAsync(diseno));
    }

    /// Host de prueba con rutas que existen solo aquí: se añaden tras el pipeline de la app, así pasan por su manejador de excepciones.
    private sealed class RutasDePrueba : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Map("/api/test/conflicto", b => b.Run(ctx => Result<Unit>.Conflict("x", new { a = 1 }).ToHttp().ExecuteAsync(ctx)));
            app.Map("/api/test/ok", b => b.Run(ctx => Result<Unit>.Success(Unit.Value).ToHttp().ExecuteAsync(ctx)));
            app.Map("/api/test/concurrencia", b => b.Run(_ => throw new DbUpdateConcurrencyException()));
        };
    }

    private HttpClient ClienteDePrueba() =>
        _e.F.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IStartupFilter, RutasDePrueba>()))
            .CreateClient(new() { BaseAddress = new Uri("https://localhost") });

    [Fact]
    public async Task Result_SeTraduceAProblemDetails()
    {
        var c = ClienteDePrueba();
        var r = await c.GetAsync("/api/test/conflicto");
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        var p = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("x", p.GetProperty("detail").GetString());
        Assert.Equal(1, p.GetProperty("detalle").GetProperty("a").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await c.GetAsync("/api/test/ok")).StatusCode);
    }

    [Fact]
    public async Task Concurrencia_SeTraduceA409()
    {
        var r = await ClienteDePrueba().GetAsync("/api/test/concurrencia");
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        var p = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Otra persona modificó esto; recarga.", p.GetProperty("detail").GetString());
    }
}
