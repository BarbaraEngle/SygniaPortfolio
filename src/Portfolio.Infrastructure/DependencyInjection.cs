using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Portfolio.Application.Abstractions;
using Portfolio.Infrastructure.Persistence;

namespace Portfolio.Infrastructure;

public static class DependencyInjection
{
    private const string ConnectionStringName = "Portfolio";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured. " +
                $"Set it in appsettings.Development.json or with the ConnectionStrings__{ConnectionStringName} environment variable.");
        }

        services.AddDbContext<PortfolioDbContext>(options => options
            .UseSqlServer(connectionString)
            // A failed save is either an expected duplicate-key race, which is handled, or an exception that
            // is logged as an error by whoever fails to handle it. EF logging it as an error too is noise.
            .ConfigureWarnings(warnings => warnings.Log(
                (RelationalEventId.CommandError, LogLevel.Debug),
                (CoreEventId.SaveChangesFailed, LogLevel.Debug))));

        services.AddScoped<ITradeStore, EfTradeStore>();
        services.AddScoped<IReferenceDataReader, EfReferenceDataReader>();
        services.AddScoped<IPortfolioSnapshotReader, StoredProcedurePortfolioSnapshotReader>();

        return services;
    }
}
