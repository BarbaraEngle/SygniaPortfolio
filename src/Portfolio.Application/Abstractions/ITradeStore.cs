using Portfolio.Domain.Entities;

namespace Portfolio.Application.Abstractions;

public interface ITradeStore
{
    /// <summary>
    /// Runs work in one transaction that holds an exclusive lock on the external reference, so that only one
    /// message at a time can read, classify and write a trade. Commits if the work succeeds, otherwise rolls
    /// back; either releases the lock.
    /// </summary>
    /// <exception cref="TradeLockTimeoutException">The lock did not become free in time. The work was not run.</exception>
    Task<T> RunExclusivelyAsync<T>(string externalRef, Func<Task<T>> work, CancellationToken cancellationToken);

    /// <summary>All stored versions of a trade, oldest first, with their instruments. Empty if the reference is new.</summary>
    Task<IReadOnlyList<TradeVersion>> GetVersionsAsync(string externalRef, CancellationToken cancellationToken);

    /// <summary>Every ingestion log entry for an external reference, oldest first.</summary>
    Task<IReadOnlyList<IngestionLogEntry>> GetIngestionLogAsync(string externalRef, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a log entry and, if it carries one, its new trade version: both or neither.
    /// </summary>
    /// <exception cref="DuplicateTradeVersionException">
    /// A version with the same external reference and as_of already exists. Nothing was saved.
    /// </exception>
    Task SaveAsync(IngestionLogEntry entry, CancellationToken cancellationToken);

    /// <summary>
    /// The quantity of an instrument held by an account (BUYs less SELLs), using the latest version of every
    /// trade on all trade dates, leaving out one external reference.
    /// </summary>
    Task<decimal> GetHoldingAsync(
        string accountId,
        int instrumentId,
        string excludingExternalRef,
        CancellationToken cancellationToken);
}

/// <summary>The database refused a second version with the same external reference and as_of.</summary>
public sealed class DuplicateTradeVersionException(Exception innerException)
    : Exception("A trade version with this external reference and as_of already exists.", innerException);

/// <summary>Another message held the lock on an external reference for too long.</summary>
public sealed class TradeLockTimeoutException()
    : Exception("Timed out waiting for the lock on this external reference.");
