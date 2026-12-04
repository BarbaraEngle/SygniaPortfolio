using Portfolio.Domain.Entities;
using Portfolio.Domain.Enums;

namespace Portfolio.Domain.Trades;

/// <summary>The result of comparing an incoming trade message with the versions already stored.</summary>
/// <param name="Outcome">Accepted, Correction, Duplicate, Ignored, Conflict or Rejected.</param>
/// <param name="ComparedVersion">
/// The version the message was judged against: the one with the same as_of for Duplicate and Conflict,
/// otherwise the latest one. Null for Accepted.
/// </param>
/// <param name="Reason">Why an Ignored or Rejected message was not applied; null for the other outcomes.</param>
public sealed record TradeClassification(
    IngestionOutcome Outcome,
    TradeVersion? ComparedVersion = null,
    string? Reason = null);

/// <summary>Decides what to do with an incoming trade message. A pure function: no I/O.</summary>
public static class TradeVersionClassifier
{
    public const string StaleReason = "Stale";

    public const string CorrectionsDisabledReason = "Corrections disabled";

    public const string AccountOrInstrumentChangedReason =
        "A correction cannot change the account or instrument; send a cancellation and a new trade.";

    /// <param name="existingVersions">All stored versions with the message's external reference, in any order.</param>
    /// <param name="asOf">The message's as_of, in UTC.</param>
    /// <param name="accountId">The message's account, as stored in the reference data (not as sent).</param>
    /// <param name="instrumentId">The message's instrument.</param>
    /// <param name="payloadHash">The message's <see cref="TradePayloadHash"/>.</param>
    /// <param name="correctionsEnabled">The state of the TradeCorrections feature flag.</param>
    public static TradeClassification Classify(
        IReadOnlyCollection<TradeVersion> existingVersions,
        DateTime asOf,
        string accountId,
        int instrumentId,
        byte[] payloadHash,
        bool correctionsEnabled)
    {
        if (existingVersions.Count == 0)
        {
            return new TradeClassification(IngestionOutcome.Accepted);
        }

        // Checked against every version, not just the latest: a re-send of v1 after v2 exists is a duplicate.
        var sameAsOf = existingVersions.FirstOrDefault(v => v.AsOf == asOf);

        if (sameAsOf is not null)
        {
            var outcome = sameAsOf.PayloadHash.AsSpan().SequenceEqual(payloadHash)
                ? IngestionOutcome.Duplicate
                : IngestionOutcome.Conflict;

            return new TradeClassification(outcome, sameAsOf);
        }

        var latest = existingVersions.MaxBy(v => v.AsOf)!;

        if (asOf > latest.AsOf)
        {
            // A trade never moves: that takes a cancellation and a new trade. The snapshot procedure relies on it.
            // Checked before the flag, so that such a message is never held as if it could be applied later.
            // Account IDs compare ignoring case, as in the database.
            if (!string.Equals(latest.AccountId, accountId, StringComparison.OrdinalIgnoreCase)
                || latest.InstrumentId != instrumentId)
            {
                return new TradeClassification(IngestionOutcome.Rejected, latest, AccountOrInstrumentChangedReason);
            }

            return correctionsEnabled
                ? new TradeClassification(IngestionOutcome.Correction, latest)
                : new TradeClassification(IngestionOutcome.Ignored, latest, CorrectionsDisabledReason);
        }

        return new TradeClassification(IngestionOutcome.Ignored, latest, StaleReason);
    }
}
