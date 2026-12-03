using Portfolio.Application.Snapshots;

namespace Portfolio.Api.Contracts;

/// <summary>
/// A portfolio snapshot. Unit cost, market value, cost, unrealised P/L and the totals are rounded to
/// 2 decimals here and nowhere earlier; quantity and price are returned as stored.
/// </summary>
public sealed record SnapshotResponse(
    string AccountId,
    DateOnly AsOfDate,
    DateTime KnownAt,
    string BaseCurrency,
    IReadOnlyList<PositionResponse> Positions,
    TotalsResponse Totals)
{
    public static SnapshotResponse From(PortfolioSnapshot snapshot) => new(
        snapshot.AccountId,
        snapshot.AsOfDate,
        snapshot.KnownAt,
        snapshot.Currency,
        snapshot.Positions
            .Select(p => new PositionResponse(
                p.Isin,
                p.Symbol,
                p.Quantity,
                Round(p.UnitCost),
                p.Price,
                p.PriceDate,
                Round(p.MarketValue),
                Round(p.Cost),
                Round(p.UnrealisedPnl)))
            .ToList(),
        // The totals are rounded from the unrounded account totals, never summed from the rounded lines.
        new TotalsResponse(
            Round(snapshot.Totals.MarketValue),
            Round(snapshot.Totals.Cost),
            Round(snapshot.Totals.UnrealisedPnl),
            snapshot.Totals.UnpricedPositionCount));

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal? Round(decimal? value) => value is { } number ? Round(number) : null;
}

public sealed record PositionResponse(
    string Isin,
    string Symbol,
    decimal Quantity,
    decimal? UnitCost,
    decimal? Price,
    DateOnly? PriceDate,
    decimal? MarketValue,
    decimal? Cost,
    decimal? UnrealisedPnl);

public sealed record TotalsResponse(
    decimal MarketValue,
    decimal Cost,
    decimal UnrealisedPnl,
    int UnpricedPositionCount);
