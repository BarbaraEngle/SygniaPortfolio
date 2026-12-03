using System.Data;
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

    // How long a message waits for another with the same external reference before the sender is asked to retry.
    private const int LockTimeoutMilliseconds = 5000;

    // sp_getapplock returns 0 or 1 when the lock is granted, and this when the wait times out.
    private const int LockRequestTimedOut = -1;

    public async Task<T> RunExclusivelyAsync<T>(
        string externalRef,
        Func<Task<T>> work,
        CancellationToken cancellationToken)
    {
        // Disposing an uncommitted transaction rolls it back. Commit and rollback both release the lock.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await TakeLockAsync(externalRef, cancellationToken);
        var result = await work();
        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    private async Task TakeLockAsync(string externalRef, CancellationToken cancellationToken)
    {
        var returnCode = new SqlParameter("@returnCode", SqlDbType.Int) { Direction = ParameterDirection.Output };

        // The database compares external references ignoring case and trailing spaces, but lock names are
        // compared exactly, so both are removed from the name.
        await db.Database.ExecuteSqlRawAsync(
            """
            DECLARE @resource nvarchar(255) = N'trade:' + UPPER(RTRIM(@externalRef));
            EXEC @returnCode = sys.sp_getapplock
                @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout;
            """,
            [
                returnCode,
                new SqlParameter("@externalRef", SqlDbType.NVarChar, 50) { Value = externalRef },
                new SqlParameter("@timeout", SqlDbType.Int) { Value = LockTimeoutMilliseconds }
            ],
            cancellationToken);

        switch ((int)returnCode.Value)
        {
            case >= 0:
                return;
            case LockRequestTimedOut:
                throw new TradeLockTimeoutException();
            default:
                throw new InvalidOperationException($"sp_getapplock failed with return code {returnCode.Value}.");
        }
    }

    public async Task<IReadOnlyList<TradeVersion>> GetVersionsAsync(
        string externalRef,
        CancellationToken cancellationToken) =>
        await db.TradeVersions
            .AsNoTracking()
            .Include(t => t.Instrument)
            .Where(t => t.ExternalRef == externalRef)
            .OrderBy(t => t.AsOf)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<IngestionLogEntry>> GetIngestionLogAsync(
        string externalRef,
        CancellationToken cancellationToken) =>
        await db.IngestionLog
            .AsNoTracking()
            .Where(e => e.ExternalRef == externalRef)
            .OrderBy(e => e.IngestionId)
            .ToListAsync(cancellationToken);

    public async Task SaveAsync(IngestionLogEntry entry, CancellationToken cancellationToken)
    {
        // Adding the entry also adds its trade version, and one SaveChanges call saves both or neither. Inside
        // RunExclusivelyAsync, EF rolls a failed save back to a savepoint, so the transaction and its lock
        // remain usable.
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
