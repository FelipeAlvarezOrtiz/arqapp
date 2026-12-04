using ArqApp.Datos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace ArqApp.Tests.Infra;

public sealed class ApiFactory(PostgresFixture pg) : WebApplicationFactory<Program>
{
    public FakeTimeProvider Reloj { get; } = new(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Arqapp", pg.ConnectionString);
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Reloj)));
    }

    /// Contexto nuevo en su propio scope: cada llamada simula otra request.
    public AppDbContext NuevoDb() => Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();
}
