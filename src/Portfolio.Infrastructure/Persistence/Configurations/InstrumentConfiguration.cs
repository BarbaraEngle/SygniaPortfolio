using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Portfolio.Domain.Entities;
using Portfolio.Infrastructure.Persistence.Seed;

namespace Portfolio.Infrastructure.Persistence.Configurations;

internal sealed class InstrumentConfiguration : IEntityTypeConfiguration<Instrument>
{
    public void Configure(EntityTypeBuilder<Instrument> builder)
    {
        builder.ToTable("Instruments");

        builder.HasKey(i => i.InstrumentId);
        builder.Property(i => i.Isin).HasMaxLength(12).IsFixedLength().IsUnicode(false);
        builder.Property(i => i.Symbol).HasMaxLength(20);
        builder.Property(i => i.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false);

        builder.HasIndex(i => i.Isin).IsUnique();

        builder.HasData(PortfolioSeed.Instruments);
    }
}
