using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Negocio.Carga;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ArqApp.Tests;

/// El cargador que usa la herramienta MCP `cargar_lote`: todo o nada, idempotente al recargar.
[Collection("api")]
public sealed class CargarLoteTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    private Task<ArqApp.Negocio.Comun.Result<ResultadoCarga>> Cargar(Guid deploy, ElementoLote[] comps, RelacionLote[]? rels = null) =>
        _e.F.Request(_e.Editor).GetRequiredService<CargarLote.Handler>().Handle(new(deploy, comps, rels ?? []), default);

    private static ElementoLote El(string clave, string tipo, string nombre, string? padre = null, JsonObject? props = null, Guid? pieza = null) =>
        new(clave, tipo, nombre, padre, pieza, null, props);

    private static readonly ElementoLote[] AsIs =
    [
        El("api", "api", "polizas-api"),
        El("ep", "endpoint", "/polizas/{id}", "api", new() { ["method"] = "get" }),
        El("db", "db", "emision-db"),
        El("t", "tabla", "POLIZA", "db"),
    ];
    private static readonly RelacionLote[] Rels = [new("api", "db", null, null, null)];

    private async Task<List<Componente>> Componentes(Guid deploy)
    {
        using var db = _e.F.NuevoDb();
        return await db.Componentes.AsNoTracking().Where(c => c.DeployId == deploy).ToListAsync();
    }

    [Fact]
    public async Task PrimeraCarga_CreaTodoComoExistente_EInfiereLaRelacion()
    {
        var d = await _e.Deploy(await _e.Proyecto("Andina"), EstadoDeploy.Borrador);

        var r = await Cargar(d, AsIs, Rels);

        Assert.True(r.IsSuccess, r.Error);
        Assert.Equal(new ResultadoCarga(4, 0, 0, 1, [], []), r.Value! with { NoIncluidos = [], Avisos = [] });
        var comps = await Componentes(d);
        Assert.All(comps, c => Assert.Equal(EstadoCambio.Existente, c.EstadoCambio));
        Assert.Equal(comps.Single(c => c.Nombre == "polizas-api").Id, comps.Single(c => c.Tipo == "endpoint").ParentId);
        using var db = _e.F.NuevoDb();
        var rel = await db.Relaciones.AsNoTracking().SingleAsync(x => x.DeployId == d);
        Assert.Equal("datos", rel.Tipo);
    }

    [Fact]
    public async Task Recarga_Igual_NoCambiaNada()
    {
        var d = await _e.Deploy(await _e.Proyecto("Andina"), EstadoDeploy.Borrador);
        await Cargar(d, AsIs, Rels);

        var r = await Cargar(d, AsIs, Rels);

        Assert.True(r.IsSuccess, r.Error);
        Assert.Equal((0, 0, 4, 0), (r.Value!.Creados, r.Value.Actualizados, r.Value.SinCambios, r.Value.RelacionesCreadas));
        Assert.Equal(4, (await Componentes(d)).Count);
    }

    [Fact]
    public async Task Recarga_ConCambios_MarcaModificado_YReportaLoQueFalta()
    {
        var d = await _e.Deploy(await _e.Proyecto("Andina"), EstadoDeploy.Borrador);
        await Cargar(d, AsIs, Rels);

        // el endpoint cambia de props; la tabla no viene en el lote; el nombre de la API cambia solo en mayúsculas
        var r = await Cargar(d, [El("api", "api", "POLIZAS-API"), El("ep", "endpoint", "/polizas/{id}", "api", new() { ["method"] = "get", ["auth"] = "jwt" }), El("db", "db", "emision-db")]);

        Assert.True(r.IsSuccess, r.Error);
        Assert.Equal((0, 1, 2), (r.Value!.Creados, r.Value.Actualizados, r.Value.SinCambios));
        Assert.Equal(["emision-db › POLIZA"], r.Value.NoIncluidos);
        var ep = (await Componentes(d)).Single(c => c.Tipo == "endpoint");
        Assert.Equal(EstadoCambio.Modificado, ep.EstadoCambio);
        Assert.Equal("jwt", ep.Props["auth"]!.GetValue<string>());
    }

    [Fact]
    public async Task ConDeployDesplegado_LoNuevoEntraComoNuevo()
    {
        var p = await _e.Proyecto("Andina");
        await _e.Deploy(p, EstadoDeploy.Desplegado, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        var d = await _e.Deploy(p, EstadoDeploy.Borrador);

        Assert.True((await Cargar(d, [El("api", "api", "polizas-api")])).IsSuccess);

        Assert.Equal(EstadoCambio.Nuevo, (await Componentes(d)).Single().EstadoCambio);
    }

    [Fact]
    public async Task LoteConErrores_NoAplicaNada_YLosListaTodos()
    {
        var d = await _e.Deploy(await _e.Proyecto("Andina"), EstadoDeploy.Borrador);

        var r = await Cargar(d,
        [
            El("api", "api", "polizas-api"),
            El("api", "api", "repetida"),
            El("x", "inventado", "x"),
            El("t", "tabla", "POLIZA", "api"),
            El("h", "endpoint", "/h", "falta"),
            El("ep", "endpoint", "/login", "api", new() { ["config"] = new JsonObject { ["Password"] = "1234" } }),
            El("a", "servicio", "a", "b"),
            El("b", "servicio", "b", "a"),
        ], [new("api", "nada", null, null, null)]);

        Assert.Equal(400, r.Status);
        var errores = Assert.IsType<string[]>(r.Detalle);
        Assert.Contains("[api] La clave está repetida.", errores);
        Assert.Contains("[x] El tipo 'inventado' no existe en el catálogo.", errores);
        Assert.Contains("[t] Un tabla no puede ir dentro de api.", errores);
        Assert.Contains("[h] El padre 'falta' no está en el lote.", errores);
        Assert.Contains("[ep] No se guardan credenciales: quita 'Password'.", errores);
        Assert.Contains("[a] El padre forma un ciclo.", errores);
        Assert.Contains("[api → nada] El destino 'nada' no está en el lote.", errores);
        Assert.Empty(await Componentes(d));
    }

    [Fact]
    public async Task DisenoCerrado_409()
    {
        var d = await _e.Deploy(await _e.Proyecto("Andina"), EstadoDeploy.Aprobado);
        Assert.Equal(409, (await Cargar(d, AsIs)).Status);
    }

    [Fact]
    public async Task PiezaDeOtroProyecto_SeReferenciaPorPiezaId_YNoSeDuplica()
    {
        var otro = await _e.Deploy(await _e.Proyecto("Siniestros"), EstadoDeploy.Desplegado, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        var ajena = await _e.Componente(otro, "api", "siniestros-api", estado: EstadoCambio.Existente);
        var d = await _e.Deploy(await _e.Proyecto("Andina"), EstadoDeploy.Borrador);
        ElementoLote[] lote = [El("api", "api", "polizas-api"), El("sin", "", "", pieza: ajena.PiezaId)];
        RelacionLote[] rels = [new("api", "sin", null, null, null)];

        var r1 = await Cargar(d, lote, rels);
        var r2 = await Cargar(d, lote, rels);

        Assert.True(r1.IsSuccess, r1.Error);
        Assert.Equal(2, r1.Value!.Creados);
        Assert.Equal((0, 2), (r2.Value!.Creados, r2.Value.SinCambios));
        Assert.Single(await Componentes(d), c => c.PiezaId == ajena.PiezaId);
    }

    [Fact]
    public async Task DtoDeEntradaYSalida_SeLigaAlEndpointComoUsa_YCalmaLaValidacion()
    {
        var d = await _e.Deploy(await _e.Proyecto("Andina"), EstadoDeploy.Borrador);
        ElementoLote[] lote =
        [
            El("api", "api", "polizas-api"),
            El("emitir", "endpoint", "/polizas", "api", new() { ["method"] = "POST" }),
            El("anular", "endpoint", "/polizas/{id}/anular", "api", new() { ["method"] = "POST" }),
            El("req", "dto", "EmitirPolizaRequest", "api", new() { ["atributos"] = "rut: string\nprima: decimal" }),
            El("res", "dto", "PolizaResponse", "api", new() { ["atributos"] = "id: int" }),
        ];
        RelacionLote[] rels =
        [
            new("emitir", "req", null, null, new() { ["rol"] = "entrada" }),
            new("emitir", "res", null, null, new() { ["rol"] = "salida" }),
        ];

        var r = await Cargar(d, lote, rels);

        Assert.True(r.IsSuccess, r.Error);
        using var db = _e.F.NuevoDb();
        var guardadas = await db.Relaciones.AsNoTracking().Where(x => x.DeployId == d).ToListAsync();
        Assert.All(guardadas, x => Assert.Equal("usa", x.Tipo));
        Assert.Equal(["entrada", "salida"], guardadas.Select(x => x.Props["rol"]!.GetValue<string>()).Order());
        var hallazgos = (await _e.F.Request(_e.Editor).GetRequiredService<ArqApp.Negocio.Disenos.ValidarArquitectura.Handler>().Handle(d, default)).Value!;
        var sinDto = hallazgos.Where(h => h.Texto.EndsWith("no tiene DTO de entrada.")).Select(h => h.ComponenteId).ToList();
        var comps = await Componentes(d);
        Assert.Equal([comps.Single(c => c.Nombre == "/polizas/{id}/anular").Id], sinDto);
    }
}
