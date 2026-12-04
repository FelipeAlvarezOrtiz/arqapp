using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Negocio.Coordinacion;
using ArqApp.Negocio.Impacto;
using ArqApp.Negocio.Semilla;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class SemillaTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly ApiFactory _f = new(pg);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() { _f.Dispose(); return Task.CompletedTask; }

    private async Task Sembrar()
    {
        var r = await _f.Request().GetRequiredService<CargarSemilla.Handler>().Handle(default);
        Assert.True(r.IsSuccess, r.Error);
    }

    [Fact]
    public async Task Semilla_ArmaElEscenarioDeLaDemo()
    {
        await Sembrar();
        await Sembrar(); // idempotente: no duplica

        using var db = _f.NuevoDb();
        Assert.Equal(2, await db.Proyectos.CountAsync());
        Assert.Equal(4, await db.Deploys.CountAsync());
        Assert.Equal(4, await db.Users.CountAsync(u => u.Email!.EndsWith("@andina.demo")));
        var d0103 = (await db.Deploys.SingleAsync(d => d.Codigo == "DEPLOY-0103")).Id;
        var piezaApi = (await db.Componentes.FirstAsync(c => c.Nombre == "polizas-api")).PiezaId;

        // Sin pendientes: se puede aprobar.
        var cambio = _f.Request(db.Users.Single(u => u.Email == "ana@andina.demo").Id).GetRequiredService<ArqApp.Negocio.Disenos.CambiarEstado.Handler>();
        Assert.True((await cambio.Handle(d0103, new(EstadoDeploy.EnRevision), default)).IsSuccess);
        var apr = await cambio.Handle(d0103, new(EstadoDeploy.Aprobado), default);
        Assert.True(apr.IsSuccess, apr.Error);

        var c = await _f.ClienteComo(Roles.Lector);
        var disputas = await c.GetFromJsonAsync<ObtenerDisputas.Disputa[]>($"/api/deploys/{d0103}/disputas", Json);
        var disputa = Assert.Single(disputas!, x => db.Componentes.Single(k => k.Id == x.ComponenteId).Nombre == "/polizas/{id}");
        Assert.Equal("Siniestros", disputa.OtroProyecto);

        var deps = await c.GetFromJsonAsync<ObtenerDependientes.Dependiente[]>($"/api/piezas/{piezaApi}/dependientes", Json);
        Assert.Contains(deps!, d => d.Nombre == "siniestros-api");

        var piezas = await c.GetFromJsonAsync<PiezaCatalogo[]>("/api/catalogo/piezas?texto=polizas", Json);
        Assert.NotEmpty(piezas!);
    }
}
