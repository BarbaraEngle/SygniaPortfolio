using System.Globalization;
using Microsoft.Extensions.Logging;
using Portfolio.Application.Abstractions;
using Portfolio.Domain.Entities;
using Portfolio.Domain.Enums;
using Portfolio.Domain.Trades;

namespace Portfolio.Application.Trades;

/// <summary>
/// Processes one trade message: check reference data, classify, persist and log.
/// Every message gets exactly one ingestion log entry.
/// </summary>
public sealed class TradeIngestionService(
    ITradeStore tradeStore,
    IReferenceDataReader referenceData,
    ITradeCorrectionsFlag correctionsFlag,
    TimeProvider timeProvider,
    ILogger<TradeIngestionService> logger)
{
    private const int MaxRejectionReasonLength = 200;

    /// <summary>Records a message that failed input validation.</summary>
    /// <param name="externalRef">As sent, or null if missing or unusable.</param>
    /// <param name="asOf">As sent (UTC), or null if missing or unusable.</param>
    public async Task<TradeIngestionResult> RejectAsync(
        IncomingMessage message,
        string? externalRef,
        DateTime? asOf,
        string reason,
        CancellationToken cancellationToken)
    {
        var entry = CreateEntry(message, externalRef, asOf, IngestionOutcome.Rejected, reason);
        await tradeStore.SaveAsync(entry, cancellationToken);

        logger.LogWarning(
            "Trade message {Outcome}: external_ref {ExternalRef}, as_of {AsOf:O}, ingestion {IngestionId}. {Reason}",
            entry.Outcome, externalRef, asOf, entry.IngestionId, reason);

        return new TradeIngestionResult(entry.Outcome, externalRef, asOf, null, entry.IngestionId, reason);
    }

    /// <summary>
    /// Processes a valid message. Rejected means the account or instrument is unknown, a correction tried to
    /// change either of them, or the trade stayed locked too long.
    /// </summary>
    public async Task<TradeIngestionResult> SubmitAsync(
        SubmitTradeCommand command,
        IncomingMessage message,
        CancellationToken cancellationToken)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["ExternalRef"] = command.ExternalRef,
            ["AccountId"] = command.AccountId,
            ["AsOf"] = command.AsOf
        });

        var account = await referenceData.FindAccountAsync(command.AccountId, cancellationToken);
        var instrument = await referenceData.FindInstrumentAsync(command.Isin, cancellationToken);

        if (account is null || instrument is null)
        {
            var unknown = new List<string>();

            if (account is null)
            {
                unknown.Add($"Unknown account {command.AccountId}.");
            }

            if (instrument is null)
            {
                unknown.Add($"Unknown instrument ISIN {command.Isin}.");
            }

            return await RejectAsync(
                message, command.ExternalRef, command.AsOf, string.Join(' ', unknown), cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(command.Symbol)
            && !string.Equals(command.Symbol, instrument.Symbol, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(
                "Symbol mismatch for {Isin}: received {ReceivedSymbol}, stored {StoredSymbol}. The ISIN is used.",
                instrument.Isin, command.Symbol, instrument.Symbol);
        }

        // Hash the stored identifiers, so that differences in casing do not look like a conflict.
        var payloadHash = TradePayloadHash.Compute(
            account.AccountId, instrument.Isin, command.Side, command.Quantity, command.Price, command.TradeDate);

        var incoming = new IncomingTrade(command, account, instrument, payloadHash);
        var correctionsEnabled = await correctionsFlag.IsEnabledAsync();
        ProcessedTrade processed;

        try
        {
            // One message at a time per external reference, so that what is read is still true when we write.
            processed = await tradeStore.RunExclusivelyAsync(
                command.ExternalRef,
                () => ProcessAsync(incoming, message, correctionsEnabled, cancellationToken),
                cancellationToken);
        }
        catch (TradeLockTimeoutException)
        {
            return await RecordTimeoutAsync(command, message, cancellationToken);
        }

        // Reported only after the commit, so that the logs never claim something that was rolled back.
        return Report(incoming, processed);
    }

    /// <summary>Read, classify and write. Must run while holding the lock on the external reference.</summary>
    private async Task<ProcessedTrade> ProcessAsync(
        IncomingTrade incoming,
        IncomingMessage message,
        bool correctionsEnabled,
        CancellationToken cancellationToken)
    {
        var classification = await ClassifyAsync(incoming, correctionsEnabled, cancellationToken);

        if (classification.Outcome is IngestionOutcome.Accepted or IngestionOutcome.Correction)
        {
            try
            {
                return await ApplyAsync(incoming, message, classification, cancellationToken);
            }
            catch (DuplicateTradeVersionException)
            {
                // Two safeguards on purpose. The lock makes messages for one trade take turns, which the unique
                // index cannot do: it only rejects an identical as_of, not an older one or a held correction.
                // The index still guards against anything that writes without taking the lock (a script, another
                // application, a future code path), and this handles its refusal.
                logger.LogWarning(
                    "Trade {ExternalRef}: a version with this as_of was saved by a writer that did not take the lock.",
                    incoming.Command.ExternalRef);

                classification = await ClassifyAsync(incoming, correctionsEnabled, cancellationToken);

                if (classification.Outcome is not (IngestionOutcome.Duplicate or IngestionOutcome.Conflict))
                {
                    throw;
                }
            }
        }

        return await RecordWithoutApplyingAsync(incoming, message, classification, cancellationToken);
    }

    private async Task<TradeClassification> ClassifyAsync(
        IncomingTrade incoming,
        bool correctionsEnabled,
        CancellationToken cancellationToken)
    {
        var versions = await tradeStore.GetVersionsAsync(incoming.Command.ExternalRef, cancellationToken);

        return TradeVersionClassifier.Classify(
            versions,
            incoming.Command.AsOf,
            incoming.Account.AccountId,
            incoming.Instrument.InstrumentId,
            incoming.PayloadHash,
            correctionsEnabled);
    }

    private async Task<ProcessedTrade> ApplyAsync(
        IncomingTrade incoming,
        IncomingMessage message,
        TradeClassification classification,
        CancellationToken cancellationToken)
    {
        var (command, account, instrument, payloadHash) = incoming;

        decimal? holdingAfter = command.Side == TradeSide.Sell
            ? await tradeStore.GetHoldingAsync(
                account.AccountId, instrument.InstrumentId, command.ExternalRef, cancellationToken) - command.Quantity
            : null;

        var version = new TradeVersion
        {
            ExternalRef = command.ExternalRef,
            AsOf = command.AsOf,
            AccountId = account.AccountId,
            InstrumentId = instrument.InstrumentId,
            Side = command.Side,
            Quantity = command.Quantity,
            Price = command.Price,
            TradeDate = command.TradeDate,
            PayloadHash = payloadHash,
            ReceivedAtUtc = UtcNow()
        };

        var entry = CreateEntry(message, command.ExternalRef, command.AsOf, classification.Outcome, null, version);
        await tradeStore.SaveAsync(entry, cancellationToken);

        var detail = classification.Outcome == IngestionOutcome.Correction
            ? $"Correction applied: {DescribeChanges(classification.ComparedVersion!, incoming)}."
            : "Trade accepted.";

        return new ProcessedTrade(classification, entry, detail, holdingAfter);
    }

    private async Task<ProcessedTrade> RecordWithoutApplyingAsync(
        IncomingTrade incoming,
        IncomingMessage message,
        TradeClassification classification,
        CancellationToken cancellationToken)
    {
        var command = incoming.Command;
        var compared = classification.ComparedVersion!;
        var changes = DescribeChanges(compared, incoming);

        var (reason, detail) = classification.Outcome switch
        {
            IngestionOutcome.Duplicate => (
                null,
                "Already received; nothing was changed."),
            IngestionOutcome.Conflict => (
                "Same as_of as a stored version, different details",
                $"A version with this as_of already exists with different details ({changes}). Nothing was changed."),
            IngestionOutcome.Rejected => (
                classification.Reason,
                classification.Reason!),
            IngestionOutcome.Ignored when IsHeldCorrection(classification) => (
                classification.Reason,
                $"Corrections are disabled, so nothing was applied. Held change: {changes}."),
            IngestionOutcome.Ignored => (
                classification.Reason,
                $"Stale: as_of is earlier than the latest version ({compared.AsOf.ToString("O", CultureInfo.InvariantCulture)}). " +
                "Nothing was changed."),
            _ => throw new InvalidOperationException($"Outcome {classification.Outcome} must be applied.")
        };

        var entry = CreateEntry(message, command.ExternalRef, command.AsOf, classification.Outcome, reason);
        await tradeStore.SaveAsync(entry, cancellationToken);

        return new ProcessedTrade(classification, entry, detail, null);
    }

    private TradeIngestionResult Report(IncomingTrade incoming, ProcessedTrade processed)
    {
        var (command, account, instrument, _) = incoming;
        var (classification, entry, detail, holdingAfter) = processed;

        long? versionId = classification.Outcome switch
        {
            IngestionOutcome.Accepted or IngestionOutcome.Correction => entry.TradeVersionId,
            IngestionOutcome.Duplicate or IngestionOutcome.Conflict => classification.ComparedVersion!.TradeVersionId,
            _ => null
        };

        if (IsHeldCorrection(classification))
        {
            var compared = classification.ComparedVersion!;

            logger.LogWarning(
                "Trade {ExternalRef} {Outcome}: correction held because corrections are disabled, ingestion " +
                "{IngestionId}. Old -> new: quantity {OldQuantity} -> {NewQuantity}, price {OldPrice} -> {NewPrice}, " +
                "trade date {OldTradeDate} -> {NewTradeDate}. Changed: {Changes}.",
                command.ExternalRef, entry.Outcome, entry.IngestionId,
                Format(compared.Quantity), Format(command.Quantity),
                Format(compared.Price), Format(command.Price),
                Format(compared.TradeDate), Format(command.TradeDate),
                DescribeChanges(compared, incoming));
        }
        else if (classification.Outcome == IngestionOutcome.Rejected)
        {
            var compared = classification.ComparedVersion!;

            logger.LogWarning(
                "Trade {ExternalRef} {Outcome}: correction would change the account or instrument, ingestion " +
                "{IngestionId}. Old -> new: account {OldAccountId} -> {NewAccountId}, instrument {OldIsin} -> " +
                "{NewIsin}. {Reason}",
                command.ExternalRef, entry.Outcome, entry.IngestionId,
                compared.AccountId, account.AccountId,
                compared.Instrument.Isin, instrument.Isin,
                classification.Reason);
        }
        else
        {
            logger.Log(
                classification.Outcome == IngestionOutcome.Conflict ? LogLevel.Warning : LogLevel.Information,
                "Trade {ExternalRef} {Outcome}: version {TradeVersionId}, ingestion {IngestionId}. {Detail}",
                command.ExternalRef, entry.Outcome, versionId, entry.IngestionId, detail);
        }

        if (holdingAfter < 0)
        {
            logger.LogWarning(
                "Oversell accepted: after SELL {ExternalRef} account {AccountId} holds {Holding} of {Isin}.",
                command.ExternalRef, account.AccountId, Format(holdingAfter.Value), instrument.Isin);
        }

        return new TradeIngestionResult(
            entry.Outcome, command.ExternalRef, command.AsOf, versionId, entry.IngestionId, detail,
            ChangesAccountOrInstrument: classification.Outcome == IngestionOutcome.Rejected);
    }

    /// <summary>Logs a message that could not be processed in time. Written outside the lock.</summary>
    private async Task<TradeIngestionResult> RecordTimeoutAsync(
        SubmitTradeCommand command,
        IncomingMessage message,
        CancellationToken cancellationToken)
    {
        var entry = CreateEntry(
            message, command.ExternalRef, command.AsOf, IngestionOutcome.Rejected,
            "Timed out waiting for another message with this external_ref");
        await tradeStore.SaveAsync(entry, cancellationToken);

        logger.LogWarning(
            "Trade {ExternalRef} {Outcome}: timed out waiting for another message with this external_ref, " +
            "ingestion {IngestionId}. The sender can retry.",
            command.ExternalRef, entry.Outcome, entry.IngestionId);

        return new TradeIngestionResult(
            entry.Outcome, command.ExternalRef, command.AsOf, null, entry.IngestionId,
            "Another message for this external_ref is still being processed, so this one was not applied. Send it again.",
            TimedOut: true);
    }

    private static bool IsHeldCorrection(TradeClassification classification) =>
        classification.Reason == TradeVersionClassifier.CorrectionsDisabledReason;

    private IngestionLogEntry CreateEntry(
        IncomingMessage message,
        string? externalRef,
        DateTime? asOf,
        IngestionOutcome outcome,
        string? reason,
        TradeVersion? version = null) => new()
        {
            ExternalRef = externalRef,
            AsOf = asOf,
            Outcome = outcome,
            RejectionReason = reason is { Length: > MaxRejectionReasonLength }
                ? reason[..MaxRejectionReasonLength]
                : reason,
            PayloadJson = message.Payload,
            CorrelationId = message.CorrelationId,
            ReceivedAtUtc = version?.ReceivedAtUtc ?? UtcNow(),
            TradeVersion = version
        };

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;

    /// <summary>Lists the business fields that differ, e.g. "quantity 120 -> 100".</summary>
    private static string DescribeChanges(TradeVersion stored, IncomingTrade incoming)
    {
        var (command, account, instrument, _) = incoming;
        var changes = new List<string>();

        Compare("account", stored.AccountId, account.AccountId);
        Compare("instrument", stored.Instrument.Isin, instrument.Isin);
        Compare("side", FormatSide(stored.Side), FormatSide(command.Side));
        Compare("quantity", Format(stored.Quantity), Format(command.Quantity));
        Compare("price", Format(stored.Price), Format(command.Price));
        Compare("trade date", Format(stored.TradeDate), Format(command.TradeDate));

        return changes.Count == 0 ? "no business fields changed" : string.Join(", ", changes);

        void Compare(string field, string before, string after)
        {
            if (!string.Equals(before, after, StringComparison.OrdinalIgnoreCase))
            {
                changes.Add($"{field} {before} -> {after}");
            }
        }
    }

    private static string FormatSide(TradeSide side) => side.ToString().ToUpperInvariant();

    private static string Format(decimal value) =>
        value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string Format(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private sealed record IncomingTrade(
        SubmitTradeCommand Command,
        Account Account,
        Instrument Instrument,
        byte[] PayloadHash);

    private sealed record ProcessedTrade(
        TradeClassification Classification,
        IngestionLogEntry Entry,
        string Detail,
        decimal? HoldingAfter);
}
