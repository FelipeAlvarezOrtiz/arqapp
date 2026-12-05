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
using System.Security.Claims;
using ArqApp.Datos;
using ArqApp.Operaciones;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ContextoOperacion>();
builder.Services.AddScoped<Deshacer>();
builder.Services.AddScoped<Vigencia>();
builder.Services.AddScoped<Copiador>();
builder.Services.AddScoped<Mezcla>();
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
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "arqapp.sesion";
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Strict;
    // Es una API: responder con códigos, no redirigir a una página de login.
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politicas.Editar, p => p.RequireRole(Roles.Administrador, Roles.Arquitecto, Roles.Editor))
    .AddPolicy(Politicas.Administrar, p => p.RequireRole(Roles.Administrador))
    .AddPolicy(Politicas.Gobernar, p => p.RequireRole(Roles.Administrador, Roles.Arquitecto))
    .AddPolicy(Politicas.Mcp, p => p.AddAuthenticationSchemes(TokenMcpHandler.Esquema).RequireAuthenticatedUser());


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
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseMiddleware<CsrfHeaderMiddleware>();
app.UseAuthentication();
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
app.MapMcp("/mcp").RequireAuthorization(Politicas.Mcp);
// La SPA: cualquier ruta que no sea /api ni /mcp devuelve index.html (un /api inexistente sigue dando 404).
// nonfile: sin él la ruta captura también main.js y compañía, y UseStaticFiles no los sirve.
app.MapFallbackToFile("/{**ruta:nonfile:regex(^(?!api(/|$)|mcp(/|$)).*$)}", "index.html");

app.Run();

public partial class Program;
