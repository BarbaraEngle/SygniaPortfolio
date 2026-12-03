using Portfolio.Domain.Enums;

namespace Portfolio.Domain.Entities;

/// <summary>
/// One accepted version of a trade. Versions are never overwritten:
/// the current trade is the version with the latest <see cref="AsOf"/>.
/// </summary>
public class TradeVersion
{
    public long TradeVersionId { get; init; }

    public required string ExternalRef { get; init; }

    /// <summary>When the administration system issued this version (UTC).</summary>
    public required DateTime AsOf { get; init; }

    public required string AccountId { get; init; }

    public required int InstrumentId { get; init; }

    public required TradeSide Side { get; init; }

    public required decimal Quantity { get; init; }

    public required decimal Price { get; init; }

    public required DateOnly TradeDate { get; init; }

    /// <summary>SHA-256 of the normalised business fields. Used to detect conflicts.</summary>
    public required byte[] PayloadHash { get; init; }

    public required DateTime ReceivedAtUtc { get; init; }

    public Account Account { get; init; } = null!;

    public Instrument Instrument { get; init; } = null!;
}
