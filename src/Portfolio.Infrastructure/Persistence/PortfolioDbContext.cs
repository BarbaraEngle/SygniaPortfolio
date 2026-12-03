using Microsoft.EntityFrameworkCore;
using Portfolio.Domain.Entities;
using Portfolio.Infrastructure.Persistence.Converters;

namespace Portfolio.Infrastructure.Persistence;

public class PortfolioDbContext(DbContextOptions<PortfolioDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Instrument> Instruments => Set<Instrument>();

    public DbSet<InstrumentPrice> Prices => Set<InstrumentPrice>();

    public DbSet<TradeVersion> TradeVersions => Set<TradeVersion>();

    public DbSet<IngestionLogEntry> IngestionLog => Set<IngestionLogEntry>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcDateTimeConverter>()
            .HaveColumnType("datetime2(7)");

        // Prices and quantities are kept at full precision; rounding happens only in API responses.
        configurationBuilder.Properties<decimal>()
            .HavePrecision(19, 6);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PortfolioDbContext).Assembly);
    }
}
