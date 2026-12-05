using System.IO.Compression;
using System.Net;
using System.Text.Json.Nodes;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.Paquete;
using ArqApp.Negocio.Semilla;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Reader;

namespace ArqApp.Tests;

/// Los casos del "Review Focus" del plan 5, sobre el zip que entrega GET /api/deploys/{id}/paquete.
[Collection("api")]
public sealed class PaqueteTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly Escenario _e = new(pg);

    public Task InitializeAsync() => _e.InitializeAsync();
    public Task DisposeAsync() => _e.DisposeAsync();

    /// Ruta dentro del zip → contenido.
    private async Task<(HttpResponseMessage R, Dictionary<string, string> Zip)> Descargar(Guid deploy, ApiFactory? f = null)
    {
        var c = await (f ?? _e.F).ClienteComo(Roles.Lector);
        var r = await c.GetAsync($"/api/deploys/{deploy}/paquete");
        if (r.StatusCode != HttpStatusCode.OK) return (r, []);
        using var zip = new ZipArchive(await r.Content.ReadAsStreamAsync());
        return (r, zip.Entries.ToDictionary(x => x.FullName, x => new StreamReader(x.Open()).ReadToEnd()));
    }

    private static ReadResult Leer(string yaml)
    {
        var s = new OpenApiReaderSettings();
        s.AddYamlReader();
        return OpenApiDocument.Parse(yaml, "yaml", s);
    }

    [Theory]
    [InlineData(EstadoDeploy.Borrador)]
    [InlineData(EstadoDeploy.EnRevision)]
    public async Task Paquete_AntesDeAprobado_409(EstadoDeploy estado)
    {
        var d = await _e.Deploy(await _e.Proyecto("Emisión"), estado, codigo: "DEPLOY-1");
        Assert.Equal(HttpStatusCode.Conflict, (await Descargar(d)).R.StatusCode);
    }

    [Fact]
    public async Task Paquete_Baja_EnTareasNoEnContrato()
    {
        var d = await _e.Deploy(await _e.Proyecto("Emisión"), EstadoDeploy.Aprobado, codigo: "DEPLOY-0103");
        var api = await _e.Componente(d, "api", "polizas-api", estado: EstadoCambio.Existente);
        var dto = await _e.Componente(d, "dto", "PolizaDto", api.Id, props: new() { ["atributos"] = "id long\nrut string\nnota string?" });
        var post = await _e.Componente(d, "endpoint", "/polizas", api.Id, props: new() { ["method"] = "POST" });
        await _e.Componente(d, "endpoint", "/polizas/{id}", api.Id, estado: EstadoCambio.Baja, props: new() { ["method"] = "GET" });
        await _e.Relacion(d, post.Id, dto.Id, "usa");

        var (r, zip) = await Descargar(d);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("application/zip", r.Content.Headers.ContentType?.MediaType);
        Assert.Equal("DEPLOY-0103.zip", r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        var tareas = zip["DEPLOY-0103/polizas-api/tasks.md"];
        Assert.Contains("Eliminar endpoint `GET /polizas/{id}`", tareas);
        Assert.Contains("`GET /polizas/{id}` ya no responde (404).", tareas);
        Assert.Contains("Crear endpoint `POST /polizas`", tareas);

        var leido = Leer(zip["DEPLOY-0103/polizas-api/openapi.yaml"]);
        Assert.Empty(leido.Diagnostic!.Errors);
        var paths = leido.Document!.Paths;
        Assert.Equal(["/polizas"], paths.Keys);
        var op = paths["/polizas"].Operations![HttpMethod.Post];
        Assert.Equal("PolizaDto", ((OpenApiSchemaReference)op.RequestBody!.Content!["application/json"].Schema!).Reference.Id);
        var esquema = leido.Document.Components!.Schemas!["PolizaDto"];
        Assert.Equal(["id", "rut"], esquema.Required!.Order());
        Assert.True(esquema.Properties!["nota"].Type!.Value.HasFlag(JsonSchemaType.Null));
        Assert.Contains("README.md", zip.Keys.Select(k => k[(k.IndexOf('/') + 1)..]));
    }

    [Fact]
    public async Task Paquete_NombresSeguros()
    {
        var d = await _e.Deploy(await _e.Proyecto("Emisión"), EstadoDeploy.Aprobado, codigo: "../DEPLOY 9");
        await _e.Componente(d, "web", "../../etc");
        await _e.Componente(d, "web", @"C:\x");
        await _e.Componente(d, "web", "..");

        var (r, zip) = await Descargar(d);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.All(zip.Keys, k =>
        {
            Assert.StartsWith("DEPLOY-9/", k);
            Assert.DoesNotContain("..", k);
            Assert.DoesNotContain('\\', k);
            Assert.DoesNotContain(':', k);
        });
        Assert.Contains("DEPLOY-9/etc/tasks.md", zip.Keys);
        Assert.Contains("DEPLOY-9/c-x/tasks.md", zip.Keys);
        Assert.Contains("DEPLOY-9/web/tasks.md", zip.Keys); // ".." no deja letras: cae al tipo
    }

    [Fact]
    public async Task Paquete_TablaModificada_MarcadaParaRevisar()
    {
        var p = await _e.Proyecto("Emisión");
        var antes = await _e.Deploy(p, EstadoDeploy.Desplegado, _e.F.Reloj.GetUtcNow().AddDays(-1), "DEPLOY-0102");
        var dbAntes = await _e.Componente(antes, "db", "emision-db", estado: EstadoCambio.Existente);
        var tablaAntes = await _e.Componente(antes, "tabla", "POLIZA", dbAntes.Id, estado: EstadoCambio.Existente,
            props: new() { ["columnas"] = "ID NUMBER PK\nRUT VARCHAR2(10) NN" });

        var d = await _e.Deploy(p, EstadoDeploy.Aprobado, codigo: "DEPLOY-0103");
        var db = await _e.Componente(d, "db", "emision-db", pieza: dbAntes.PiezaId, baseId: dbAntes.Id, estado: EstadoCambio.Existente,
            props: new() { ["motor"] = "Oracle" });
        await _e.Componente(d, "tabla", "POLIZA", db.Id, tablaAntes.PiezaId, tablaAntes.Id, EstadoCambio.Modificado,
            new() { ["columnas"] = "ID NUMBER PK\nRUT VARCHAR2(12) NN\nPRIMA NUMBER(12,2)" });
        await _e.Componente(d, "tabla", "ENDOSO", db.Id, props: new() { ["columnas"] = "ID NUMBER PK\nPOLIZA_ID NUMBER NN FK → POLIZA(ID)" });

        var (r, zip) = await Descargar(d);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var ddl = zip["DEPLOY-0103/emision-db/ddl.sql"];
        var lineas = ddl.Split('\n');

        // La nueva va como CREATE ejecutable.
        Assert.Contains("CREATE TABLE ENDOSO (", lineas);
        Assert.Contains("  CONSTRAINT FK_ENDOSO_POLIZA FOREIGN KEY (POLIZA_ID) REFERENCES POLIZA (ID)", lineas);
        // La modificada no tiene ninguna línea sin comentar: solo la marca, las diferencias y el CREATE de referencia.
        Assert.Contains("-- MODIFICADA: POLIZA: escribir el ALTER; DDL completo de referencia:", lineas);
        Assert.Contains("-- + columna nueva: PRIMA NUMBER(12,2)", lineas);
        Assert.Contains("-- ~ columna cambiada: RUT VARCHAR2(10) NN → RUT VARCHAR2(12) NN", lineas);
        Assert.Contains("-- CREATE TABLE POLIZA (", lineas);
        Assert.DoesNotContain("CREATE TABLE POLIZA (", lineas);
        Assert.Contains("`ddl.sql` revisado y aplicado", zip["DEPLOY-0103/emision-db/tasks.md"]);
    }

    [Fact]
    public async Task Paquete_OpenApiValido()
    {
        // La semilla solo siembra en una base sin usuarios, y el Escenario ya creó los suyos: va en una base propia.
        using var f = new ApiFactory(pg);
        var r = await f.Request().GetRequiredService<CargarSemilla.Handler>().Handle(default);
        Assert.True(r.IsSuccess, r.Error);
        List<Guid> deploys;
        using (var db0 = f.NuevoDb())
        using (var db = f.NuevoDb(db0.Users.Single(u => u.Email == "ana@andina.demo").Id))
        {
            // El paquete se pide desde Aprobado: los que no lo están se dejan así directo en la base.
            foreach (var d in await db.Deploys.Where(d => d.Estado == EstadoDeploy.Borrador || d.Estado == EstadoDeploy.EnRevision).ToListAsync())
                d.Estado = EstadoDeploy.Aprobado;
            await db.SaveChangesAsync();
            deploys = await db.Deploys.Select(d => d.Id).ToListAsync();
        }

        var contratos = 0;
        foreach (var d in deploys)
        {
            var (resp, zip) = await Descargar(d, f);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            foreach (var (ruta, yaml) in zip.Where(kv => kv.Key.EndsWith("/openapi.yaml")))
            {
                var leido = Leer(yaml);
                Assert.True(leido.Diagnostic!.Errors.Count == 0, $"{ruta}: {string.Join("; ", leido.Diagnostic.Errors.Select(x => x.Message))}");
                Assert.NotEmpty(leido.Document!.Paths);
                contratos++;
            }
        }
        Assert.True(contratos > 0, "La semilla debería producir al menos un openapi.yaml.");
    }

    [Theory]
    [InlineData("ID NUMBER PK\nNOMBRE", "CREATE TABLE T (\n  ID                 NUMBER NOT NULL,\n  NOMBRE             VARCHAR2(100),\n  CONSTRAINT PK_T PRIMARY KEY (ID)\n);")]
    [InlineData("A NN\nB_ID NUMBER FK → OTRA", "CREATE TABLE T (\n  A                  VARCHAR2(100) NOT NULL,\n  B_ID               NUMBER,\n  CONSTRAINT FK_T_OTRA FOREIGN KEY (B_ID) REFERENCES OTRA (B_ID)\n);")]
    public void Ddl_Tabla_ComoElPrototipo(string columnas, string esperado) => Assert.Equal(esperado, Ddl.Tabla("T", columnas));
}
