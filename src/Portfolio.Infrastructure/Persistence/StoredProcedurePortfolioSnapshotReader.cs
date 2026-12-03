using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Portfolio.Application.Abstractions;
using Portfolio.Application.Snapshots;

namespace Portfolio.Infrastructure.Persistence;

/// <summary>
/// Reads snapshots from dbo.usp_GetPortfolioSnapshot, so that the API and the database give the same answer.
/// </summary>
internal sealed class StoredProcedurePortfolioSnapshotReader(PortfolioDbContext db) : IPortfolioSnapshotReader
{
    private const string InstrumentRow = "INSTRUMENT";
    private const string AccountRow = "ACCOUNT";

    public async Task<PortfolioSnapshot> GetSnapshotAsync(
        string accountId,
        DateOnly asOfDate,
        DateTime? knownAt,
        CancellationToken cancellationToken)
    {
        var rows = await db.Database
            .SqlQueryRaw<Row>(
                "EXEC dbo.usp_GetPortfolioSnapshot @AccountId = @AccountId, @AsOfDate = @AsOfDate, @KnownAt = @KnownAt",
                new SqlParameter("@AccountId", SqlDbType.NVarChar, 20) { Value = accountId },
                new SqlParameter("@AsOfDate", SqlDbType.Date) { Value = asOfDate.ToDateTime(TimeOnly.MinValue) },
                new SqlParameter("@KnownAt", SqlDbType.DateTime2) { Scale = 7, Value = (object?)knownAt ?? DBNull.Value })
            .ToListAsync(cancellationToken);

        // The procedure returns the instrument rows in display order, then exactly one account row.
        var account = rows.Single(r => r.RowType == AccountRow);
        var positions = rows
            .Where(r => r.RowType == InstrumentRow)
            .Select(r => new SnapshotPosition(
                r.Isin!, r.Symbol!, r.Quantity!.Value, r.UnitCost, r.Price, r.PriceDate,
                r.MarketValue, r.Cost, r.UnrealisedPnl))
            .ToList();

        return new PortfolioSnapshot(
            account.AccountId,
            account.AsOfDate,
            DateTime.SpecifyKind(account.KnownAt, DateTimeKind.Utc),
            account.Currency,
            positions,
            new SnapshotTotals(
                account.MarketValue!.Value,
                account.Cost!.Value,
                account.UnrealisedPnl!.Value,
                account.UnpricedPositionCount!.Value));
    }

    /// <summary>A row of the procedure's result set. Property names match its column names.</summary>
    private sealed class Row
    {
        public string RowType { get; set; } = null!;

        public string AccountId { get; set; } = null!;

        public string? Isin { get; set; }

        public string? Symbol { get; set; }

        public decimal? Quantity { get; set; }

        public decimal? UnitCost { get; set; }

        public decimal? Price { get; set; }

        public DateOnly? PriceDate { get; set; }

        public decimal? MarketValue { get; set; }

        public decimal? Cost { get; set; }

        public decimal? UnrealisedPnl { get; set; }

        public int? UnpricedPositionCount { get; set; }

        public string Currency { get; set; } = null!;

        public DateOnly AsOfDate { get; set; }

        public DateTime KnownAt { get; set; }
    }
}
