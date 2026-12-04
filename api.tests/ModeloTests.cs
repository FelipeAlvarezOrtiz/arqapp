using System.Text.Json.Nodes;
using ArqApp.Datos;
using ArqApp.Tests.Infra;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class ModeloTests(PostgresFixture pg) : IDisposable
{
    private readonly ApiFactory _f = new(pg);
    private Guid _u;

    public void Dispose() => _f.Dispose();

    /// Contexto firmado por un Editor (toda mutación del modelo debe tener autor).
    private async Task<AppDbContext> Db() => _f.NuevoDb(_u == default ? _u = await _f.CrearUsuario(ArqApp.Auth.Roles.Editor) : _u);

    /// Proyecto + pieza + deploy mínimos para colgar componentes.
    private async Task<(Deploy deploy, Pieza pieza)> Base(AppDbContext db)
    {
        var ahora = _f.Reloj.GetUtcNow();
        var p = new Proyecto { Id = Guid.NewGuid(), Nombre = "AURORA", Origen = OrigenProyecto.AsIs, CreadoEn = ahora };
        var pieza = new Pieza { Id = Guid.NewGuid(), Tipo = "api", ProyectoDuenoId = p.Id, CreadoEn = ahora };
        var d = new Deploy { Id = Guid.NewGuid(), ProyectoId = p.Id, Nombre = "As-is", Fecha = new DateOnly(2026, 12, 4), CreadoEn = ahora };
        db.AddRange(p, pieza, d);
        await db.SaveChangesAsync();
        return (d, pieza);
    }

    private Componente NuevoComponente(Deploy d, Pieza pieza, string nombre, JsonObject? props = null) => new()
    {
        Id = Guid.NewGuid(), DeployId = d.Id, PiezaId = pieza.Id, Tipo = "api", Nombre = nombre,
        EstadoCambio = EstadoCambio.Existente, Props = props ?? [], ModificadoEn = _f.Reloj.GetUtcNow(),
    };

    [Fact]
    public void Tablas_EnSnakeCase()
    {
        using var db = _f.NuevoDb();
        var t = db.Model.FindEntityType(typeof(Componente))!;
        Assert.Equal("componente", t.GetTableName());
        Assert.Equal("modificado_en", t.FindProperty(nameof(Componente.ModificadoEn))!.GetColumnName());
    }

    [Fact]
    public async Task Componente_RoundTrip_ConPropsJson()
    {
        Guid id;
        using (var db = await Db())
        {
            var (d, pieza) = await Base(db);
            var c = NuevoComponente(d, pieza, "polizas-api", new JsonObject { ["framework"] = ".NET 11", ["host"] = "srv-01" });
            db.Add(c);
            await db.SaveChangesAsync();
            id = c.Id;
        }
        using var db2 = await Db();
        var leido = await db2.Componentes.SingleAsync(x => x.Id == id);
        Assert.Equal("srv-01", (string?)leido.Props["host"]);
    }

    [Fact]
    public async Task Instantes_SeGuardanEnUtc()
    {
        var instante = _f.Reloj.GetUtcNow();
        Guid id;
        using (var db = await Db())
        {
            var p = new Proyecto { Id = Guid.NewGuid(), Nombre = "Siniestros", Origen = OrigenProyecto.Nuevo, CreadoEn = instante };
            db.Add(p);
            await db.SaveChangesAsync();
            id = p.Id;
        }
        using var db2 = await Db();
        var leido = await db2.Proyectos.SingleAsync(x => x.Id == id);
        Assert.Equal(TimeSpan.Zero, leido.CreadoEn.Offset);
        Assert.Equal(instante, leido.CreadoEn);
    }

    [Fact]
    public async Task Deploy_CodigoDuplicado_Falla()
    {
        using var db = await Db();
        var (d, _) = await Base(db);
        var codigo = $"DEPLOY-{Guid.NewGuid():N}"[..20];
        db.AddRange(
            new Deploy { Id = Guid.NewGuid(), ProyectoId = d.ProyectoId, Nombre = "a", Codigo = null, Fecha = d.Fecha, CreadoEn = d.CreadoEn },
            new Deploy { Id = Guid.NewGuid(), ProyectoId = d.ProyectoId, Nombre = "b", Codigo = null, Fecha = d.Fecha, CreadoEn = d.CreadoEn });
        await db.SaveChangesAsync(); // dos nulos no chocan

        db.AddRange(
            new Deploy { Id = Guid.NewGuid(), ProyectoId = d.ProyectoId, Nombre = "c", Codigo = codigo, Fecha = d.Fecha, CreadoEn = d.CreadoEn },
            new Deploy { Id = Guid.NewGuid(), ProyectoId = d.ProyectoId, Nombre = "d", Codigo = codigo, Fecha = d.Fecha, CreadoEn = d.CreadoEn });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Concurrencia_Xmin()
    {
        Guid id;
        using (var db = await Db())
        {
            var (d, pieza) = await Base(db);
            var c = NuevoComponente(d, pieza, "pagos-api");
            db.Add(c);
            await db.SaveChangesAsync();
            id = c.Id;
        }
        using var a = await Db();
        using var b = await Db();
        var ca = await a.Componentes.SingleAsync(x => x.Id == id);
        var cb = await b.Componentes.SingleAsync(x => x.Id == id);
        ca.Nombre = "pagos-api-a";
        await a.SaveChangesAsync();
        cb.Nombre = "pagos-api-b";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }
}
