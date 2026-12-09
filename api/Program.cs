using ArqApp.Auth;
using ArqApp.Mcp;
using Microsoft.AspNetCore.Authentication;
using ArqApp.Catalogo;
using ArqApp.Negocio.Comun;
using ArqApp.Negocio.Disenos;
using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Negocio.Coordinacion;
using ArqApp.Negocio.Edicion;
using ArqApp.Negocio.Impacto;
using ArqApp.Negocio.Paquete;
using ArqApp.Negocio.Proyectos;
using ArqApp.Negocio.Wiki;
using ArqApp.Negocio.EnVivo;
using System.Security.Claims;
using ArqApp.Datos;
using ArqApp.Operaciones;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ContextoOperacion>();
builder.Services.AddScoped<Deshacer>();
builder.Services.AddScoped<Vigencia>();
builder.Services.AddScoped<Acceso>();
builder.Services.AddScoped<Copiador>();
builder.Services.AddScoped<Mezcla>();
builder.Services.AddScoped<AvisoCambios>();
builder.Services.AddSingleton<Presencia>();
builder.Services.AddHostedService<RevisarSesiones>();
builder.Services.AddSignalR();
builder.Services.AddScoped<ArqApp.Negocio.CatalogoGlobal.Candidatas>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddHandlers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorConcurrencia>();
builder.Services.AddSingleton(CatalogoTipos.Cargar(Path.Combine(AppContext.BaseDirectory, "catalog", "tipos.json")));
builder.Services.AddDbContext<AppDbContext>(o => o
    .UseNpgsql(builder.Configuration.GetConnectionString("Arqapp"))
    .UseSnakeCaseNamingConvention());

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TokenMcpHandler>(TokenMcpHandler.Esquema, null);
builder.Services.AddIdentityCore<Usuario>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.AllowedForNewUsers = true;
        o.Password.RequiredLength = 12; // NIST 800-63B: el largo pesa más que la composición
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddErrorDescriber<ErroresIdentity>();
// El logout cambia el sello de seguridad; con este intervalo, una cookie robada deja de servir en a lo más un minuto.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.ConfigureApplicationCookie(o =>
{
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
    o.Cookie.Name = "arqapp.sesion";
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Strict;
    // Es una API: responder con códigos, no redirigir a una página de login.
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politicas.Editar, p => p.RequireRole(Roles.Administrador, Roles.Arquitecto, Roles.JP, Roles.Dev))
    .AddPolicy(Politicas.Administrar, p => p.RequireRole(Roles.Administrador))
    .AddPolicy(Politicas.Gobernar, p => p.RequireRole(Roles.Administrador, Roles.Arquitecto))
    .AddPolicy(Politicas.Mcp, p => p.AddAuthenticationSchemes(TokenMcpHandler.Esquema).RequireAuthenticatedUser());

// Límite de intentos de login por IP (contra password spraying); complementa el bloqueo por cuenta.
// shortcut: detrás de IIS/F5 todas las IP son la del proxy; ese día va UseForwardedHeaders con KnownProxies.
builder.Services.AddRateLimiter(o =>
{
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = ctx.RequestServices.GetRequiredService<IConfiguration>().GetValue("Seguridad:LoginPorMinuto", 10),
            Window = TimeSpan.FromMinutes(1),
        }));
    o.OnRejected = async (c, _) =>
    {
        var espera = c.Lease.TryGetMetadata(MetadataName.RetryAfter, out var t) ? (int)Math.Ceiling(t.TotalSeconds) : 60;
        c.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        c.HttpContext.Response.Headers.RetryAfter = espera.ToString();
        await c.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new()
        {
            HttpContext = c.HttpContext,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Detail = "Demasiados intentos. Espera un minuto y vuelve a intentar." },
        });
    };
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<HerramientasLectura>()
    .WithTools<HerramientasEscritura>()
    .WithPrompts<PromptsArq>();

var app = builder.Build();

// Al compilar, GetDocument.Insider arranca la app solo para leer el OpenAPI: sin tocar la base.
var generandoOpenApi = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

if (!generandoOpenApi)
using (var scope = app.Services.CreateScope())
{
    if (app.Environment.IsDevelopment())
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    var rm = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
    foreach (var rol in Roles.Todos)
        if (!await rm.RoleExistsAsync(rol)) await rm.CreateAsync(new IdentityRole<Guid>(rol));
    await MigrarRoles.EjecutarAsync(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<TimeProvider>());
    var wiki = await scope.ServiceProvider.GetRequiredService<SembrarWiki.Handler>().Handle(Path.Combine(AppContext.BaseDirectory, "wiki"), default);
    if (!wiki.IsSuccess) throw new InvalidOperationException($"La semilla de la wiki falló: {wiki.Error}");
    if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Semilla:Activa"))
    {
        var r = await scope.ServiceProvider.GetRequiredService<ArqApp.Negocio.Semilla.CargarSemilla.Handler>().Handle(default);
        if (!r.IsSuccess) throw new InvalidOperationException($"La semilla de la demo falló: {r.Error}");
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseHttpsRedirection();
app.Use((ctx, next) =>
{
    // Scalar (solo en Development) trae sus propios scripts; el resto, SPA incluida, va con CSP.
    if (!ctx.Request.Path.StartsWithSegments("/scalar"))
    {
        var h = ctx.Response.Headers;
        h.ContentSecurityPolicy = "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
        h.XContentTypeOptions = "nosniff";
        h["Referrer-Policy"] = "strict-origin-when-cross-origin";
        h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    }
    return next(ctx);
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseMiddleware<CsrfHeaderMiddleware>();
app.UseAuthentication();
app.UseRateLimiter();
app.Use(async (ctx, next) =>
{
    // Firma las operaciones de la request con el usuario autenticado; /mcp es solo Bearer y firma como MCP.
    var op = ctx.RequestServices.GetRequiredService<ContextoOperacion>();
    var user = ctx.User;
    if (ctx.Request.Path.StartsWithSegments("/mcp"))
    {
        user = (await ctx.AuthenticateAsync(TokenMcpHandler.Esquema)).Principal ?? new ClaimsPrincipal();
        op.Via = ViaOperacion.MCP;
    }
    if (Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) op.UsuarioId = id;
    await next(ctx);
    // Después de la request, ya confirmada la transacción: avisa a quienes tienen abiertos los diseños que cambiaron.
    if (ctx.Response.StatusCode < 400)
        await ctx.RequestServices.GetRequiredService<AvisoCambios>().EnviarAsync(ctx.Request.Headers[AvisoCambios.Header]);
});
app.UseAuthorization();

app.MapGet("/api/salud", () => new { estado = "ok" });
app.MapAuth();
app.MapUsuarios();
app.MapCatalogo();
app.MapProyectos();
app.MapDisenos();
app.MapEdicion();
app.MapCatalogoGlobal();
app.MapCoordinacion();
app.MapImpacto();
app.MapPaquete();
app.MapTokensMcp();
app.MapWiki();
app.MapMcp("/mcp").RequireAuthorization(Politicas.Mcp);
app.MapHub<DisenoHub>("/hubs/diseno");
// La SPA: cualquier ruta que no sea /api, /mcp ni /hubs devuelve index.html (un /api inexistente sigue dando 404).
// nonfile: sin él la ruta captura también main.js y compañía, y UseStaticFiles no los sirve.
app.MapFallbackToFile("/{**ruta:nonfile:regex(^(?!api(/|$)|mcp(/|$)|hubs(/|$)).*$)}", "index.html");

app.Run();

public partial class Program;
