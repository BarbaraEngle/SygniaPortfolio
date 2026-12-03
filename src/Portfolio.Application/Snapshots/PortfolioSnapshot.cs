namespace Portfolio.Application.Snapshots;

/// <summary>An account's positions and valuation. Values are unrounded.</summary>
/// <param name="KnownAt">The system time (UTC) the snapshot was produced for.</param>
public sealed record PortfolioSnapshot(
    string AccountId,
    DateOnly AsOfDate,
    DateTime KnownAt,
    string Currency,
    IReadOnlyList<SnapshotPosition> Positions,
    SnapshotTotals Totals);

/// <summary>
/// One instrument held. Without a price, <paramref name="Price"/>, <paramref name="PriceDate"/>,
/// <paramref name="MarketValue"/> and <paramref name="UnrealisedPnl"/> are null. Without a BUY,
/// <paramref name="UnitCost"/>, <paramref name="Cost"/> and <paramref name="UnrealisedPnl"/> are null.
/// </summary>
public sealed record SnapshotPosition(
    string Isin,
    string Symbol,
    decimal Quantity,
    decimal? UnitCost,
    decimal? Price,
    DateOnly? PriceDate,
    decimal? MarketValue,
    decimal? Cost,
    decimal? UnrealisedPnl);

/// <summary>Account totals over the priced positions only.</summary>
public sealed record SnapshotTotals(
    decimal MarketValue,
    decimal Cost,
    decimal UnrealisedPnl,
    int UnpricedPositionCount);
