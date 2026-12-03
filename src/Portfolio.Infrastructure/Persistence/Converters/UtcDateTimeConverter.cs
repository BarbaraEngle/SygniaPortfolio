using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Portfolio.Infrastructure.Persistence.Converters;

/// <summary>
/// All timestamps are UTC. datetime2 does not store the kind, so values read back are marked as UTC.
/// Local values are converted to UTC before saving; unspecified values are taken to be UTC already.
/// </summary>
internal sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value,
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
    {
    }
}
