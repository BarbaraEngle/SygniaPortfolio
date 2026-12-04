using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Portfolio.Domain.Entities;
using Portfolio.Infrastructure.Persistence.Converters;
using Portfolio.Infrastructure.Persistence.Seed;

namespace Portfolio.Infrastructure.Persistence.Configurations;

internal sealed class TradeVersionConfiguration : IEntityTypeConfiguration<TradeVersion>
{
    public void Configure(EntityTypeBuilder<TradeVersion> builder)
    {
        builder.ToTable("TradeVersions", table =>
        {
            table.HasCheckConstraint("CK_TradeVersions_Side", "[Side] IN ('BUY', 'SELL')");
            table.HasCheckConstraint("CK_TradeVersions_Quantity_Positive", "[Quantity] > 0");
            table.HasCheckConstraint("CK_TradeVersions_Price_Positive", "[Price] > 0");
        });

        builder.HasKey(t => t.TradeVersionId);
        builder.Property(t => t.ExternalRef).HasMaxLength(50);
        builder.Property(t => t.AccountId).HasMaxLength(20);
        builder.Property(t => t.Side).HasConversion<TradeSideConverter>().HasMaxLength(4).IsUnicode(false);
        builder.Property(t => t.PayloadHash).HasMaxLength(32).IsFixedLength();

        // One row per version: this is what stops a re-send being stored twice, even under concurrency.
        // Also serves ingestion's lookup of a trade's versions.
        builder.HasIndex(t => new { t.ExternalRef, t.AsOf })
            .IsUnique();

        // Covers the snapshot procedure: seeks an account's versions, already latest first within each trade.
        // Also serves the foreign key to Accounts.
        builder.HasIndex(t => new { t.AccountId, t.ExternalRef, t.AsOf })
            .IsDescending(false, false, true)
            .IncludeProperties(t => new { t.InstrumentId, t.Side, t.Quantity, t.Price, t.TradeDate });

        builder.HasOne(t => t.Account)
            .WithMany()
            .HasForeignKey(t => t.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Instrument)
            .WithMany()
            .HasForeignKey(t => t.InstrumentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(PortfolioSeed.TradeVersions);
    }
}
