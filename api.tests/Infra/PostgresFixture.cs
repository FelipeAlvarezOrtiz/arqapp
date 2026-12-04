using Testcontainers.PostgreSql;

namespace ArqApp.Tests.Infra;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _pg.GetConnectionString();

    public Task InitializeAsync() => _pg.StartAsync();

    public Task DisposeAsync() => _pg.DisposeAsync().AsTask();
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<PostgresFixture>;
