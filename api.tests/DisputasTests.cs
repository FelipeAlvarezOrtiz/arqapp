using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.Coordinacion;
using ArqApp.Tests.Infra;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class DisputasTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    private async Task<ObtenerDisputas.Disputa[]> Disputas(Guid deploy)
    {
        var r = await (await _e.F.ClienteComo(Roles.Lector)).GetAsync($"/api/deploys/{deploy}/disputas");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<ObtenerDisputas.Disputa[]>(Json))!;
    }

    private async Task Asignar(Guid componente, Guid usuario)
    {
        using var db = _e.F.NuevoDb(_e.Editor);
        db.Componentes.Single(c => c.Id == componente).AsignadoA = usuario;
        await db.SaveChangesAsync();
    }

    /// Una pieza existente en AURORA, y un diseño propio y otro de Siniestros que la usan.
    private async Task<(Guid Aqui, Guid Otro, Componente CAqui, Componente COtro)> Dos(EstadoCambio aqui, EstadoCambio otro, EstadoDeploy estadoOtro = EstadoDeploy.Borrador)
    {
        var baseD = await _e.Deploy(await _e.Proyecto("AURORA"), EstadoDeploy.Desplegado, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        var origen = await _e.Componente(baseD, "api", "polizas-api", estado: EstadoCambio.Existente);
        var d1 = await _e.Deploy(await _e.Proyecto("Cobranza"), EstadoDeploy.Borrador, codigo: "DEPLOY-1");
        var d2 = await _e.Deploy(await _e.Proyecto("Siniestros"), estadoOtro, codigo: "DEPLOY-2");
        var c1 = await _e.Componente(d1, "api", "polizas-api", pieza: origen.PiezaId, estado: aqui);
        var c2 = await _e.Componente(d2, "api", "polizas-api", pieza: origen.PiezaId, estado: otro);
        return (d1, d2, c1, c2);
    }

    [Fact]
    public async Task Disputa_MismaPiezaModificadaEnOtroDiseno()
    {
        var m = await Dos(EstadoCambio.Modificado, EstadoCambio.Modificado);
        await Asignar(m.COtro.Id, _e.Editor2);
        var d = Assert.Single(await Disputas(m.Aqui));
        Assert.Equal(m.CAqui.Id, d.ComponenteId);
        Assert.Equal(m.CAqui.PiezaId, d.PiezaId);
        Assert.Equal(m.Otro, d.OtroDeployId);
        Assert.Equal("DEPLOY-2", d.OtroCodigo);
        Assert.Equal("Siniestros", d.OtroProyecto);
        Assert.Equal("Beto", d.AsignadoA);
    }

    [Fact]
    public async Task Disputa_AunqueAquiNoEsteTocada()
    {
        var m = await Dos(EstadoCambio.Existente, EstadoCambio.Modificado);
        Assert.Single(await Disputas(m.Aqui));
    }

    [Fact]
    public async Task Disputa_NuevosConMismoNombre()
    {
        var d1 = await _e.Deploy(await _e.Proyecto("Cobranza"), EstadoDeploy.Borrador, codigo: "DEPLOY-1");
        var d2 = await _e.Deploy(await _e.Proyecto("Siniestros"), EstadoDeploy.EnRevision, codigo: "DEPLOY-2");
        var a = await _e.Componente(d1, "tabla", "TABLA_NUEVA");
        await _e.Componente(d2, "tabla", "  tabla_nueva ");
        await _e.Componente(d2, "api", "tabla_nueva");
        var d = Assert.Single(await Disputas(d1));
        Assert.Equal(a.Id, d.ComponenteId);
        Assert.Equal(d2, d.OtroDeployId);
    }

    [Fact]
    public async Task SinDisputa_SiElOtroEstaCerrado()
    {
        var m = await Dos(EstadoCambio.Modificado, EstadoCambio.Modificado, EstadoDeploy.Aprobado);
        Assert.Empty(await Disputas(m.Aqui));
    }

    [Fact]
    public async Task SinDisputa_SiElOtroNoLaToca()
    {
        var m = await Dos(EstadoCambio.Modificado, EstadoCambio.Existente);
        Assert.Empty(await Disputas(m.Aqui));
    }
}
