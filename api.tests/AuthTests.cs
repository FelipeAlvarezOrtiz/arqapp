using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using ArqApp.Auth;
using ArqApp.Tests.Infra;

namespace ArqApp.Tests;

[Collection("api")]
public sealed class AuthTests(PostgresFixture pg) : IDisposable
{
    private readonly ApiFactory _f = new(pg);

    public void Dispose() => _f.Dispose();

    private HttpClient Cliente()
    {
        var c = _f.ClienteSinCsrf();
        c.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.Header, "1");
        return c;
    }

    private static object Cuenta(string email = "felipe@arqapp.test") => new { email, nombre = "Felipe", password = ApiFactory.Clave };

    [Fact]
    public async Task PrimeraCuenta_CreaAdministrador()
    {
        var c = Cliente();
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/auth/primera-cuenta", Cuenta())).StatusCode);
        (await c.PostAsJsonAsync("/api/auth/login", new { email = "felipe@arqapp.test", password = ApiFactory.Clave })).EnsureSuccessStatusCode();
        var yo = await c.GetFromJsonAsync<JsonObject>("/api/auth/yo");
        Assert.Equal("Administrador", (string?)yo!["rol"]);
        Assert.Equal("Felipe", (string?)yo["nombre"]);
    }

    [Fact]
    public async Task PrimeraCuenta_SegundaVez_Devuelve409()
    {
        var c = Cliente();
        (await c.PostAsJsonAsync("/api/auth/primera-cuenta", Cuenta())).EnsureSuccessStatusCode();
        var r = await c.PostAsJsonAsync("/api/auth/primera-cuenta", Cuenta("otro@arqapp.test"));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        using var db = _f.NuevoDb();
        Assert.Equal(1, db.Users.Count());
    }

    [Fact]
    public async Task Login_Cookie_EsHttpOnlyYStrict()
    {
        var c = Cliente();
        await c.PostAsJsonAsync("/api/auth/primera-cuenta", Cuenta());
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email = "felipe@arqapp.test", password = ApiFactory.Clave });
        var cookie = r.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("arqapp.sesion=")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("secure", cookie);
    }

    [Fact]
    public async Task Login_Incorrecto_Devuelve401_YLuegoBloquea()
    {
        var c = Cliente();
        await c.PostAsJsonAsync("/api/auth/primera-cuenta", Cuenta());
        var mala = new { email = "felipe@arqapp.test", password = "Incorrecta-1" };
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/login", mala)).StatusCode);
        Assert.Equal((HttpStatusCode)423, (await c.PostAsJsonAsync("/api/auth/login", mala)).StatusCode);
        // Bloqueada: ni la clave correcta entra.
        var buena = new { email = "felipe@arqapp.test", password = ApiFactory.Clave };
        Assert.Equal((HttpStatusCode)423, (await c.PostAsJsonAsync("/api/auth/login", buena)).StatusCode);
    }

    [Fact]
    public async Task Login_CuartoIntento_Devuelve429()
    {
        using var f = new ApiFactory(pg, loginPorMinuto: 3);
        var c = f.ClienteSinCsrf();
        c.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.Header, "1");
        var mala = new { email = "nadie@arqapp.test", password = "Incorrecta-1" };
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/login", mala)).StatusCode);
        var r = await c.PostAsJsonAsync("/api/auth/login", mala);
        Assert.Equal(HttpStatusCode.TooManyRequests, r.StatusCode);
        Assert.NotNull(r.Headers.RetryAfter);
    }

    [Fact]
    public async Task Logout_InvalidaLaCookieEnElServidor()
    {
        var c = Cliente();
        await c.PostAsJsonAsync("/api/auth/primera-cuenta", Cuenta());
        var login = await c.PostAsJsonAsync("/api/auth/login", new { email = "felipe@arqapp.test", password = ApiFactory.Clave });
        var cookie = login.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("arqapp.sesion=")).Split(';')[0];
        (await c.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();
        _f.Reloj.Advance(TimeSpan.FromMinutes(2)); // pasa el intervalo de validación del sello

        var robada = _f.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        robada.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await robada.GetAsync("/api/auth/yo")).StatusCode);
    }

    [Fact]
    public async Task Respuestas_TraenCabecerasDeSeguridad()
    {
        var r = await Cliente().GetAsync("/api/salud");
        Assert.Contains("frame-ancestors 'none'", r.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.True(r.Headers.Contains("Referrer-Policy"));
        Assert.True(r.Headers.Contains("Permissions-Policy"));
    }

    [Fact]
    public async Task Yo_SinSesion_Devuelve401()
    {
        var r = await Cliente().GetAsync("/api/auth/yo");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Logout_CierraLaSesion()
    {
        var c = await _f.ClienteComo(Roles.Editor);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/yo")).StatusCode);
    }

    [Fact]
    public async Task Post_SinHeaderCsrf_Devuelve403()
    {
        var conCsrf = await _f.ClienteComo(Roles.Administrador); // sesión válida
        conCsrf.DefaultRequestHeaders.Remove(CsrfHeaderMiddleware.Header);
        var r = await conCsrf.PostAsJsonAsync("/api/usuarios", new { email = "x@arqapp.test", nombre = "X", password = ApiFactory.Clave, rol = Roles.Lector });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task CrearUsuario_ComoEditor_Devuelve403()
    {
        var c = await _f.ClienteComo(Roles.Editor);
        var r = await c.PostAsJsonAsync("/api/usuarios", new { email = "x@arqapp.test", nombre = "X", password = ApiFactory.Clave, rol = Roles.Lector });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task CrearUsuario_ComoAdministrador_Devuelve201()
    {
        var c = await _f.ClienteComo(Roles.Administrador);
        var r = await c.PostAsJsonAsync("/api/usuarios", new { email = "nuevo@arqapp.test", nombre = "Nuevo", password = ApiFactory.Clave, rol = Roles.Revisor });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    [Fact]
    public async Task CrearUsuario_RolInexistente_Devuelve400()
    {
        var c = await _f.ClienteComo(Roles.Administrador);
        var r = await c.PostAsJsonAsync("/api/usuarios", new { email = "nuevo@arqapp.test", nombre = "Nuevo", password = ApiFactory.Clave, rol = "Dios" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}
