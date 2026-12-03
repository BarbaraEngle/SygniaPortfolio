using Portfolio.Application.Snapshots;

namespace Portfolio.Application.Abstractions;

public interface IPortfolioSnapshotReader
{
    /// <summary>The positions and valuation of an existing account, at full precision.</summary>
    /// <param name="asOfDate">Business date: trades and prices up to and including it.</param>
    /// <param name="knownAt">Use only trade versions issued by then (UTC). Null means now.</param>
    Task<PortfolioSnapshot> GetSnapshotAsync(
        string accountId,
        DateOnly asOfDate,
        DateTime? knownAt,
        CancellationToken cancellationToken);
}
