using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Portfolio.Application.Abstractions;
using Portfolio.Domain.Entities;
using Portfolio.Domain.Enums;

namespace Portfolio.Infrastructure.Persistence;

internal sealed class EfTradeStore(PortfolioDbContext db) : ITradeStore
{
    // SQL Server error numbers for a duplicate key in a unique index or constraint.
    private const int DuplicateKeyInUniqueIndex = 2601;
    private const int DuplicateKeyInConstraint = 2627;

    public async Task<IReadOnlyList<TradeVersion>> GetVersionsAsync(
        string externalRef,
        CancellationToken cancellationToken) =>
        await db.TradeVersions
            .AsNoTracking()
            .Include(t => t.Instrument)
            .Where(t => t.ExternalRef == externalRef)
            .OrderBy(t => t.AsOf)
            .ToListAsync(cancellationToken);

    public async Task SaveAsync(IngestionLogEntry entry, CancellationToken cancellationToken)
    {
        // Adding the entry also adds its trade version; one SaveChanges call is one transaction.
        db.IngestionLog.Add(entry);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException
        {
            Number: DuplicateKeyInUniqueIndex or DuplicateKeyInConstraint
        })
        {
            db.ChangeTracker.Clear();
            throw new DuplicateTradeVersionException(exception);
        }
    }

    public Task<decimal> GetHoldingAsync(
        string accountId,
        int instrumentId,
        string excludingExternalRef,
        CancellationToken cancellationToken) =>
        // The latest version of each trade is picked before filtering matters: an older version that
        // matches this account and instrument is excluded because a newer version of it exists.
        db.TradeVersions
            .Where(t => t.AccountId == accountId
                && t.InstrumentId == instrumentId
                && t.ExternalRef != excludingExternalRef
                && !db.TradeVersions.Any(newer => newer.ExternalRef == t.ExternalRef && newer.AsOf > t.AsOf))
            .SumAsync(t => t.Side == TradeSide.Buy ? t.Quantity : -t.Quantity, cancellationToken);
}
