using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Portfolio.Domain.Entities;
using Portfolio.Domain.Enums;

namespace Portfolio.Infrastructure.Persistence.Configurations;

internal sealed class IngestionLogEntryConfiguration : IEntityTypeConfiguration<IngestionLogEntry>
{
    public void Configure(EntityTypeBuilder<IngestionLogEntry> builder)
    {
        var outcomes = string.Join(", ", Enum.GetNames<IngestionOutcome>().Select(name => $"'{name}'"));

        builder.ToTable("IngestionLog", table =>
            table.HasCheckConstraint("CK_IngestionLog_Outcome", $"[Outcome] IN ({outcomes})"));

        builder.HasKey(e => e.IngestionId);
        builder.Property(e => e.ExternalRef).HasMaxLength(50);
        builder.Property(e => e.Outcome).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(e => e.RejectionReason).HasMaxLength(200);
        builder.Property(e => e.CorrelationId).HasMaxLength(64);

        builder.HasOne(e => e.TradeVersion)
            .WithMany()
            .HasForeignKey(e => e.TradeVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
