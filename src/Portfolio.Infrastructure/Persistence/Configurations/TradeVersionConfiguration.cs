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
        // The included columns let the snapshot procedure rank versions without key lookups.
        builder.HasIndex(t => new { t.ExternalRef, t.AsOf })
            .IsUnique()
            .IncludeProperties(t => new { t.AccountId, t.InstrumentId, t.Side, t.Quantity, t.Price, t.TradeDate });

        // Finds an account's trades for the snapshot procedure. Also serves the foreign key to Accounts.
        builder.HasIndex(t => new { t.AccountId, t.ExternalRef, t.AsOf });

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
