using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Infrastructure.Persistence;
using Testcontainers.MsSql;

namespace Portfolio.Tests;

/// <summary>
/// The real API, in memory, on a throwaway SQL Server container with the real migrations applied
/// (schema, seed data and the snapshot procedure). Needs Docker.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private WebApplicationFactory<Program>? _api;

    public HttpClient CreateClient() => _api!.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task InitializeAsync()
    {
        await _sqlServer.StartAsync();

        // The container's connection string points at master; the migrations create this database.
        var connectionString = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "Portfolio"
        }.ConnectionString;

        _api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            // Not Development, so appsettings.Development.json and its connection string are never read.
            builder.UseEnvironment("Testing");
            // UseSetting, because the connection string is read while services are being registered.
            builder.UseSetting("ConnectionStrings:Portfolio", connectionString);
            builder.UseSetting("FeatureManagement:TradeCorrections", "true");
        });

        await using var scope = _api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PortfolioDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_api is not null)
        {
            await _api.DisposeAsync();
        }

        await _sqlServer.DisposeAsync();
    }
}
