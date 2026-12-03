using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Portfolio.Domain.Entities;

namespace Portfolio.Infrastructure.Persistence.Configurations;

internal sealed class InstrumentPriceConfiguration : IEntityTypeConfiguration<InstrumentPrice>
{
    public void Configure(EntityTypeBuilder<InstrumentPrice> builder)
    {
        builder.ToTable("Prices", table =>
            table.HasCheckConstraint("CK_Prices_Price_Positive", "[Price] > 0"));

        builder.HasKey(p => new { p.InstrumentId, p.PriceDate });

        builder.HasOne(p => p.Instrument)
            .WithMany()
            .HasForeignKey(p => p.InstrumentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
