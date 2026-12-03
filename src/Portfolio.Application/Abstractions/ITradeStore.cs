using Portfolio.Domain.Entities;

namespace Portfolio.Application.Abstractions;

public interface ITradeStore
{
    /// <summary>All stored versions of a trade, with their instruments. Empty if the reference is new.</summary>
    Task<IReadOnlyList<TradeVersion>> GetVersionsAsync(string externalRef, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a log entry and, if it carries one, its new trade version, in one transaction.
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
