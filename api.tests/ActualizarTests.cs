using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class ActualizarTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);
    private static readonly DateTimeOffset T = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    /// AURORA D1 desplegado (polizas-api › /polizas/{id} --datos--> aurora-db › POLIZA); A y B creados desde D1.
    private sealed record Base(HttpClient C, Guid Proyecto, Guid A, Guid B, Componente Api, Componente Ep, Componente Bd, Componente Tabla);

    private async Task<Base> Aurora()
    {
        var p = await _e.Proyecto("AURORA");
        var d1 = await _e.Deploy(p, EstadoDeploy.Desplegado, T);
        var api = await _e.Componente(d1, "api", "polizas-api", estado: EstadoCambio.Existente);
        var ep = await _e.Componente(d1, "endpoint", "/polizas/{id}", parent: api.Id, estado: EstadoCambio.Existente);
        var bd = await _e.Componente(d1, "db", "aurora-db", estado: EstadoCambio.Existente);
        var tabla = await _e.Componente(d1, "tabla", "POLIZA", parent: bd.Id, estado: EstadoCambio.Existente);
        await _e.Relacion(d1, ep.Id, tabla.Id, "datos");
        var c = await _e.F.ClienteComo(Roles.Arquitecto);
        return new(c, p, await Crear(c, p), await Crear(c, p), api, ep, bd, tabla);
    }

    private static async Task<Guid> Crear(HttpClient c, Guid proyecto)
    {
        var r = await c.PostAsJsonAsync($"/api/proyectos/{proyecto}/disenos", new { nombre = "Sprint" });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonNode>())!["disenoId"]!.GetValue<Guid>();
    }

    private async Task<Componente> En(Guid deploy, Guid pieza)
    {
        using var db = _e.F.NuevoDb();
        return await db.Componentes.SingleAsync(x => x.DeployId == deploy && x.PiezaId == pieza);
    }

    /// Modifica el componente de la pieza en ese diseño, firmado por Ana.
    private async Task Tocar(Guid deploy, Guid pieza, Action<Componente> cambio)
    {
        using var db = _e.F.NuevoDb(_e.Editor);
        cambio(await db.Componentes.SingleAsync(x => x.DeployId == deploy && x.PiezaId == pieza));
        await db.SaveChangesAsync();
    }

    private Task Renombrar(Guid deploy, Guid pieza, string nombre) =>
        Tocar(deploy, pieza, x => { x.Nombre = nombre; x.EstadoCambio = EstadoCambio.Modificado; });

    private async Task PonerEstado(Guid deploy, EstadoDeploy estado, DateTimeOffset? desplegadoEn = null)
    {
        using var db = _e.F.NuevoDb(_e.Editor);
        var d = await db.Deploys.SingleAsync(x => x.Id == deploy);
        (d.Estado, d.DesplegadoEn, d.Codigo) = (estado, desplegadoEn ?? d.DesplegadoEn, $"DEPLOY-{deploy:N}");
        await db.SaveChangesAsync();
    }

    private Task Desplegar(Guid deploy) => PonerEstado(deploy, EstadoDeploy.Desplegado, _e.F.Reloj.GetUtcNow());

    private static Task<HttpResponseMessage> Actualizar(HttpClient c, Guid deploy, object? resoluciones = null) =>
        c.PostAsJsonAsync($"/api/deploys/{deploy}/actualizar", new { resoluciones = resoluciones ?? new { } });

    private static async Task<JsonNode> Plan(HttpClient c, Guid deploy)
    {
        var r = await c.GetAsync($"/api/deploys/{deploy}/actualizacion");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonNode>())!;
    }

    private async Task<List<Relacion>> Relaciones(Guid deploy)
    {
        using var db = _e.F.NuevoDb();
        return await db.Relaciones.Where(x => x.DeployId == deploy).ToListAsync();
    }

    [Fact]
    public async Task Actualizar_NoTocadoPorMi_TomaDesplegada()
    {
        var b = await Aurora();
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/v2");
        await Desplegar(b.B);

        var plan = await Plan(b.C, b.A);
        Assert.Equal(4, plan["automaticos"]!.GetValue<int>());
        Assert.Equal(0, plan["nuevas"]!.GetValue<int>());
        Assert.Empty(plan["conflictos"]!.AsArray());

        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A)).StatusCode);
        var ep = await En(b.A, b.Ep.PiezaId);
        Assert.Equal("/polizas/{id}/v2", ep.Nombre);
        Assert.Equal(EstadoCambio.Existente, ep.EstadoCambio);
        Assert.Equal((await En(b.B, b.Ep.PiezaId)).Id, ep.BaseId);
        Assert.Single(await Relaciones(b.A));
    }

    [Fact]
    public async Task Actualizar_SoloMio_SeQueda()
    {
        var b = await Aurora();
        await Renombrar(b.A, b.Api.PiezaId, "polizas-api-v2");
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/v2");
        await Desplegar(b.B);

        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A)).StatusCode);
        var api = await En(b.A, b.Api.PiezaId);
        Assert.Equal("polizas-api-v2", api.Nombre);
        Assert.Equal(EstadoCambio.Modificado, api.EstadoCambio);
        Assert.Equal((await En(b.B, b.Api.PiezaId)).Id, api.BaseId);
    }

    [Fact]
    public async Task Actualizar_AmbosIgual_SoloRebase()
    {
        var b = await Aurora();
        await Renombrar(b.A, b.Ep.PiezaId, "/polizas/{id}/v2");
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/v2");
        await Desplegar(b.B);

        Assert.Empty((await Plan(b.C, b.A))["conflictos"]!.AsArray());
        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A)).StatusCode);
        var ep = await En(b.A, b.Ep.PiezaId);
        Assert.Equal("/polizas/{id}/v2", ep.Nombre);
        Assert.Equal(EstadoCambio.Modificado, ep.EstadoCambio);
        Assert.Equal((await En(b.B, b.Ep.PiezaId)).Id, ep.BaseId);
    }

    [Fact]
    public async Task Actualizar_Conflicto_SinResolucion_409_YNadaCambia()
    {
        var b = await Aurora();
        await Renombrar(b.A, b.Ep.PiezaId, "/polizas/{id}/mia");
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/desplegada");
        await Desplegar(b.B);

        var conflicto = Assert.Single((await Plan(b.C, b.A))["conflictos"]!.AsArray())!;
        Assert.Equal(b.Ep.PiezaId, conflicto["piezaId"]!.GetValue<Guid>());
        Assert.Equal("/polizas/{id}/mia", conflicto["mia"]!["nombre"]!.GetValue<string>());
        Assert.Equal("/polizas/{id}/desplegada", conflicto["desplegada"]!["nombre"]!.GetValue<string>());

        var r = await Actualizar(b.C, b.A);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        var det = (await r.Content.ReadFromJsonAsync<JsonNode>())!["detalle"]!.AsArray();
        Assert.Equal(b.Ep.PiezaId, Assert.Single(det)!["piezaId"]!.GetValue<Guid>());

        var ep = await En(b.A, b.Ep.PiezaId);
        Assert.Equal("/polizas/{id}/mia", ep.Nombre);
        Assert.Equal(b.Ep.Id, ep.BaseId);
        Assert.Equal(b.Api.Id, (await En(b.A, b.Api.PiezaId)).BaseId); // tampoco se rebasó lo automático
    }

    [Fact]
    public async Task Actualizar_Conflicto_ResueltoMia()
    {
        var b = await Aurora();
        await Renombrar(b.A, b.Ep.PiezaId, "/polizas/{id}/mia");
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/desplegada");
        await Desplegar(b.B);

        var res = new Dictionary<Guid, string> { [b.Ep.PiezaId] = "mia" };
        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A, res)).StatusCode);
        var ep = await En(b.A, b.Ep.PiezaId);
        Assert.Equal("/polizas/{id}/mia", ep.Nombre);
        Assert.Equal(EstadoCambio.Modificado, ep.EstadoCambio);
        Assert.Equal((await En(b.B, b.Ep.PiezaId)).Id, ep.BaseId);
    }

    [Fact]
    public async Task Actualizar_Conflicto_ResueltoDesplegada()
    {
        var b = await Aurora();
        await Renombrar(b.A, b.Ep.PiezaId, "/polizas/{id}/mia");
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/desplegada");
        await Desplegar(b.B);

        var res = new Dictionary<Guid, string> { [b.Ep.PiezaId] = "desplegada" };
        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A, res)).StatusCode);
        var ep = await En(b.A, b.Ep.PiezaId);
        Assert.Equal("/polizas/{id}/desplegada", ep.Nombre);
        Assert.Equal(EstadoCambio.Existente, ep.EstadoCambio);
        Assert.Equal((await En(b.B, b.Ep.PiezaId)).Id, ep.BaseId);
    }

    [Fact]
    public async Task Actualizar_ResolucionInvalida_400()
    {
        var b = await Aurora();
        await Renombrar(b.A, b.Ep.PiezaId, "/polizas/{id}/mia");
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/desplegada");
        await Desplegar(b.B);

        var res = new Dictionary<Guid, string> { [b.Ep.PiezaId] = "ambas" };
        Assert.Equal(HttpStatusCode.BadRequest, (await Actualizar(b.C, b.A, res)).StatusCode);
        Assert.Equal(b.Ep.Id, (await En(b.A, b.Ep.PiezaId)).BaseId);
    }

    [Fact]
    public async Task Actualizar_RetiradaEnDesplegado_BorraSiNoLaToque()
    {
        var b = await Aurora();
        await Tocar(b.B, b.Tabla.PiezaId, x => x.EstadoCambio = EstadoCambio.Baja);
        await Desplegar(b.B);

        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A)).StatusCode);
        using var db = _e.F.NuevoDb();
        Assert.False(await db.Componentes.AnyAsync(x => x.DeployId == b.A && x.PiezaId == b.Tabla.PiezaId));
        Assert.Empty(await Relaciones(b.A));
        Assert.Equal(3, await db.Componentes.CountAsync(x => x.DeployId == b.A));
    }

    [Fact]
    public async Task Actualizar_RetiradaEnDesplegado_NoBorraSiToqueAlgoDebajo()
    {
        var b = await Aurora();
        await Tocar(b.B, b.Bd.PiezaId, x => x.EstadoCambio = EstadoCambio.Baja);
        await _e.Componente(b.A, "tabla", "PAGO", parent: (await En(b.A, b.Bd.PiezaId)).Id); // tabla nueva dentro de la BD
        await Desplegar(b.B);

        var conflicto = Assert.Single((await Plan(b.C, b.A))["conflictos"]!.AsArray())!;
        Assert.Equal(b.Bd.PiezaId, conflicto["piezaId"]!.GetValue<Guid>());
        Assert.Null(conflicto["desplegada"]);
        Assert.Equal(HttpStatusCode.Conflict, (await Actualizar(b.C, b.A)).StatusCode);
    }

    [Fact]
    public async Task Actualizar_RetiradaEnDesplegado_NoBorraSiTengoPasosHaciaElla()
    {
        var b = await Aurora();
        var ep = await En(b.A, b.Ep.PiezaId);
        var tabla = await En(b.A, b.Tabla.PiezaId);
        await _e.Relacion(b.A, ep.Id, tabla.Id, "datos", orden: 2); // paso nuevo hacia POLIZA
        await Tocar(b.B, b.Tabla.PiezaId, x => x.EstadoCambio = EstadoCambio.Baja);
        await Desplegar(b.B);

        var conflictos = (await Plan(b.C, b.A))["conflictos"]!.AsArray();
        Assert.Contains(conflictos, x => x!["piezaId"]!.GetValue<Guid>() == b.Tabla.PiezaId && x["desplegada"] is null);
        Assert.Equal(HttpStatusCode.Conflict, (await Actualizar(b.C, b.A)).StatusCode);
        Assert.Contains(await Relaciones(b.A), r => r.OrigenId == ep.Id && r.DestinoId == tabla.Id && r.Orden == 2);
    }

    [Fact]
    public async Task Actualizar_RelacionesPropias_CuentanComoTocado()
    {
        var b = await Aurora();
        var ep = await En(b.A, b.Ep.PiezaId);
        var bd = await En(b.A, b.Bd.PiezaId);
        await _e.Relacion(b.A, ep.Id, bd.Id, "datos", orden: 2); // A solo agrega un paso; el endpoint sigue Existente
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/v2");
        await Desplegar(b.B);

        var conflicto = Assert.Single((await Plan(b.C, b.A))["conflictos"]!.AsArray())!;
        Assert.Equal(b.Ep.PiezaId, conflicto["piezaId"]!.GetValue<Guid>());
        Assert.Equal(HttpStatusCode.Conflict, (await Actualizar(b.C, b.A)).StatusCode);
        Assert.Contains(await Relaciones(b.A), r => r.OrigenId == ep.Id && r.DestinoId == bd.Id);
    }

    [Fact]
    public async Task Actualizar_AgregaPiezasNuevasDelMapa()
    {
        var b = await Aurora();
        var apiB = await En(b.B, b.Api.PiezaId);
        var y = await _e.Componente(b.B, "endpoint", "/polizas", parent: apiB.Id);
        await Desplegar(b.B);

        var plan = await Plan(b.C, b.A);
        Assert.Equal(1, plan["nuevas"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A)).StatusCode);
        var nuevo = await En(b.A, y.PiezaId);
        Assert.Equal(EstadoCambio.Existente, nuevo.EstadoCambio);
        Assert.Equal(y.Id, nuevo.BaseId);
        Assert.Equal((await En(b.A, b.Api.PiezaId)).Id, nuevo.ParentId);
    }

    [Fact]
    public async Task Actualizar_TrasActualizar_YaNoEstaDesactualizado()
    {
        var b = await Aurora();
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/v2");
        await _e.Componente(b.B, "endpoint", "/polizas", parent: (await En(b.B, b.Api.PiezaId)).Id);
        await Desplegar(b.B);
        await PonerEstado(b.A, EstadoDeploy.EnImplementacion);

        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A)).StatusCode);
        var r = await b.C.PostAsJsonAsync($"/api/deploys/{b.A}/estado", new { estado = "Desplegado" });
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
    }

    [Fact]
    public async Task Actualizar_DisenoCerradoSinConflictos_204()
    {
        var b = await Aurora();
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/v2");
        await Desplegar(b.B);
        await PonerEstado(b.A, EstadoDeploy.Aprobado);

        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A)).StatusCode);
        Assert.Equal("/polizas/{id}/v2", (await En(b.A, b.Ep.PiezaId)).Nombre);
    }

    [Fact]
    public async Task Actualizar_DisenoCerradoConConflictos_409()
    {
        var b = await Aurora();
        await Renombrar(b.A, b.Ep.PiezaId, "/polizas/{id}/mia");
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/desplegada");
        await Desplegar(b.B);
        await PonerEstado(b.A, EstadoDeploy.Aprobado);

        var res = new Dictionary<Guid, string> { [b.Ep.PiezaId] = "mia" };
        Assert.Equal(HttpStatusCode.Conflict, (await Actualizar(b.C, b.A, res)).StatusCode);
        Assert.Equal(b.Ep.Id, (await En(b.A, b.Ep.PiezaId)).BaseId);
    }

    [Fact]
    public async Task Actualizar_SeDeshaceEnteroDeUnaVez()
    {
        var b = await Aurora();
        await Renombrar(b.B, b.Ep.PiezaId, "/polizas/{id}/v2");
        await Tocar(b.B, b.Tabla.PiezaId, x => x.EstadoCambio = EstadoCambio.Baja);
        var y = await _e.Componente(b.B, "endpoint", "/polizas", parent: (await En(b.B, b.Api.PiezaId)).Id);
        await Desplegar(b.B);

        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, b.A)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await b.C.PostAsync($"/api/deploys/{b.A}/deshacer", null)).StatusCode);

        var ep = await En(b.A, b.Ep.PiezaId);
        Assert.Equal("/polizas/{id}", ep.Nombre);
        Assert.Equal(b.Ep.Id, ep.BaseId);
        Assert.Equal(b.Tabla.Id, (await En(b.A, b.Tabla.PiezaId)).BaseId);
        Assert.Single(await Relaciones(b.A));
        using var db = _e.F.NuevoDb();
        Assert.False(await db.Componentes.AnyAsync(x => x.DeployId == b.A && x.PiezaId == y.PiezaId));
    }

    private static async Task<bool> Desactualizado(HttpClient c, Guid deploy) =>
        (await c.GetFromJsonAsync<JsonNode>($"/api/deploys/{deploy}"))!["desactualizado"]!.GetValue<bool>();

    [Fact]
    public async Task Actualizar_TomarDesplegada_TraeDestinosNuevos()
    {
        var b = await Aurora();
        var s = await Crear(b.C, await _e.Proyecto("Siniestros")); // Siniestros usa el endpoint de AURORA desde el catálogo
        Assert.Equal(HttpStatusCode.Created, (await b.C.PostAsJsonAsync($"/api/deploys/{s}/desde-catalogo", new { piezaId = b.Ep.PiezaId })).StatusCode);
        var y = await _e.Componente(b.B, "tabla", "TABLA_Y", parent: (await En(b.B, b.Bd.PiezaId)).Id);
        await _e.Relacion(b.B, (await En(b.B, b.Ep.PiezaId)).Id, y.Id, "datos", orden: 2); // AURORA agrega un paso nuevo y despliega
        await Desplegar(b.B);

        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, s)).StatusCode);
        var tablaY = await En(s, y.PiezaId);
        Assert.Equal((await En(s, b.Bd.PiezaId)).Id, tablaY.ParentId);
        var ep = await En(s, b.Ep.PiezaId);
        Assert.Contains(await Relaciones(s), r => r.OrigenId == ep.Id && r.DestinoId == tablaY.Id && r.Orden == 2);
        Assert.False(await Desactualizado(b.C, s));
    }

    [Fact]
    public async Task Actualizar_PiezaBajoPadreRetirado_NoQuedaDesactualizadoParaSiempre()
    {
        var b = await Aurora();
        var sini = await _e.Proyecto("Siniestros");
        var ds = await _e.Deploy(sini, EstadoDeploy.Desplegado, T.AddHours(1));
        var api = await _e.Componente(ds, "api", "polizas-api", pieza: b.Api.PiezaId, baseId: b.Api.Id, estado: EstadoCambio.Existente);
        await _e.Componente(ds, "endpoint", "/polizas/{id}/siniestros", parent: api.Id); // de Siniestros, bajo la API de AURORA
        var s = await Crear(b.C, sini);
        await Tocar(b.B, b.Ep.PiezaId, x => x.EstadoCambio = EstadoCambio.Baja);
        await Tocar(b.B, b.Api.PiezaId, x => x.EstadoCambio = EstadoCambio.Baja); // AURORA retira polizas-api
        await Desplegar(b.B);

        Assert.True(await Desactualizado(b.C, s));
        Assert.Equal(HttpStatusCode.NoContent, (await Actualizar(b.C, s)).StatusCode);
        Assert.False(await Desactualizado(b.C, s));
    }

    [Fact]
    public async Task Actualizar_ResolucionesContradictorias_400_YNadaCambia()
    {
        var b = await Aurora();
        await Renombrar(b.A, b.Tabla.PiezaId, "POLIZA_A");
        await Renombrar(b.B, b.Tabla.PiezaId, "POLIZA_B");
        await Tocar(b.B, b.Bd.PiezaId, x => x.EstadoCambio = EstadoCambio.Baja);
        await Desplegar(b.B);

        var res = new Dictionary<Guid, string> { [b.Bd.PiezaId] = "desplegada", [b.Tabla.PiezaId] = "mia" };
        var r = await Actualizar(b.C, b.A, res);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("POLIZA_A", (await r.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!.GetValue<string>());
        Assert.Equal("POLIZA_A", (await En(b.A, b.Tabla.PiezaId)).Nombre);
        Assert.Equal(b.Bd.Id, (await En(b.A, b.Bd.PiezaId)).BaseId);
    }
}
