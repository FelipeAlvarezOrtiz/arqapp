using System.Net.Http.Json;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Operaciones;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace ArqApp.Tests.Infra;

/// Cada instancia usa su propia base de datos dentro del contenedor compartido.
public sealed class ApiFactory(PostgresFixture pg, int loginPorMinuto = 100_000) : WebApplicationFactory<Program>
{
    public const string Clave = "Clave-Segura1";

    public FakeTimeProvider Reloj { get; } = new(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));

    private readonly string _cadena = new NpgsqlConnectionStringBuilder(pg.ConnectionString) { Database = $"t_{Guid.NewGuid():N}" }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Arqapp", _cadena);
        builder.UseSetting("Semilla:Activa", "false");
        builder.UseSetting("Seguridad:LoginPorMinuto", loginPorMinuto.ToString()); // TestServer no trae IP: todas las pruebas caen en la misma partición
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Reloj)));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) NpgsqlConnection.ClearAllPools(); // cada factory deja conexiones en pool; sin esto se agota max_connections
    }

    /// Scope nuevo = una request simulada (un grupo de operaciones), firmada por `usuario` si se da.
    public IServiceProvider Request(Guid? usuario = null)
    {
        var sp = Services.CreateScope().ServiceProvider;
        sp.GetRequiredService<ContextoOperacion>().UsuarioId = usuario;
        return sp;
    }

    public AppDbContext NuevoDb(Guid? usuario = null) => Request(usuario).GetRequiredService<AppDbContext>();

    public async Task<Guid> CrearUsuario(string rol, string? nombre = null)
    {
        var email = $"{rol.ToLowerInvariant()}-{Guid.NewGuid():N}@arqapp.test";
        using var scope = Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var u = new Usuario { Id = Guid.NewGuid(), UserName = email, Email = email, Nombre = nombre ?? rol };
        (await um.CreateAsync(u, Clave)).AssertOk();
        (await um.AddToRoleAsync(u, rol)).AssertOk();
        return u.Id;
    }

    /// Cliente HTTPS (la cookie es Secure), con cookies y sin el header CSRF.
    public HttpClient ClienteSinCsrf() => CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = true });

    /// Crea un usuario con ese rol, inicia sesión y devuelve el cliente con el header CSRF puesto.
    public async Task<HttpClient> ClienteComo(string rol)
    {
        var id = await CrearUsuario(rol);
        string email;
        using (var db = NuevoDb()) email = db.Users.Single(u => u.Id == id).Email!;
        var c = ClienteSinCsrf();
        c.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.Header, "1");
        (await c.PostAsJsonAsync("/api/auth/login", new { email, password = Clave })).EnsureSuccessStatusCode();
        return c;
    }
}

internal static class IdentityResultExt
{
    public static void AssertOk(this IdentityResult r) => Assert.True(r.Succeeded, string.Join("; ", r.Errors.Select(e => e.Description)));
}
