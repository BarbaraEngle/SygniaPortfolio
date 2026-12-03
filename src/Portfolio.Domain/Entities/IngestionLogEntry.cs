using Portfolio.Domain.Enums;

namespace Portfolio.Domain.Entities;

/// <summary>Operational audit: one entry for every message received.</summary>
public class IngestionLogEntry
{
    public long IngestionId { get; init; }

    /// <summary>As sent. Null when missing or unusable; see <see cref="PayloadJson"/>.</summary>
    public string? ExternalRef { get; init; }

    /// <summary>As sent (UTC). Null when missing or unusable; see <see cref="PayloadJson"/>.</summary>
    public DateTime? AsOf { get; init; }

    public required IngestionOutcome Outcome { get; init; }

    /// <summary>Set only if a trade version was created.</summary>
    public long? TradeVersionId { get; init; }

    public string? RejectionReason { get; init; }

    /// <summary>The raw message.</summary>
    public required string PayloadJson { get; init; }

    /// <summary>Links the entry to the structured logs.</summary>
    public required string CorrelationId { get; init; }

    public required DateTime ReceivedAtUtc { get; init; }

    public TradeVersion? TradeVersion { get; init; }
}
