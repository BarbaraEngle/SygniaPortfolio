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

    /// <summary>Processes a valid message. Rejected means the account or instrument is unknown.</summary>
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
        var classification = await ClassifyAsync(incoming, correctionsEnabled, cancellationToken);

        if (classification.Outcome is IngestionOutcome.Accepted or IngestionOutcome.Correction)
        {
            try
            {
                return await ApplyAsync(incoming, message, classification, cancellationToken);
            }
            catch (DuplicateTradeVersionException)
            {
                // An identical as_of was stored between our read and our write. The unique index is the final guard.
                logger.LogInformation("Another message with the same external_ref and as_of was saved first.");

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

        return TradeVersionClassifier.Classify(versions, incoming.Command.AsOf, incoming.PayloadHash, correctionsEnabled);
    }

    private async Task<TradeIngestionResult> ApplyAsync(
        IncomingTrade incoming,
        IncomingMessage message,
        TradeClassification classification,
        CancellationToken cancellationToken)
    {
        var (command, account, instrument, payloadHash) = incoming;

        // Read before saving, so that a failure here cannot report an error for a trade that was stored.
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

        logger.LogInformation(
            "Trade {ExternalRef} {Outcome}: version {TradeVersionId}, ingestion {IngestionId}. {Detail}",
            command.ExternalRef, entry.Outcome, version.TradeVersionId, entry.IngestionId, detail);

        if (holdingAfter < 0)
        {
            logger.LogWarning(
                "Oversell accepted: after SELL {ExternalRef} account {AccountId} holds {Holding} of {Isin}.",
                command.ExternalRef, account.AccountId, Format(holdingAfter.Value), instrument.Isin);
        }

        return new TradeIngestionResult(
            entry.Outcome, command.ExternalRef, command.AsOf, version.TradeVersionId, entry.IngestionId, detail);
    }

    private async Task<TradeIngestionResult> RecordWithoutApplyingAsync(
        IncomingTrade incoming,
        IncomingMessage message,
        TradeClassification classification,
        CancellationToken cancellationToken)
    {
        var command = incoming.Command;
        var compared = classification.ComparedVersion!;
        var held = classification.IgnoredReason == TradeVersionClassifier.CorrectionsDisabledReason;
        var changes = DescribeChanges(compared, incoming);

        var (reason, detail) = classification.Outcome switch
        {
            IngestionOutcome.Duplicate => (
                null,
                "Already received; nothing was changed."),
            IngestionOutcome.Conflict => (
                "Same as_of as a stored version, different details",
                $"A version with this as_of already exists with different details ({changes}). Nothing was changed."),
            IngestionOutcome.Ignored when held => (
                classification.IgnoredReason,
                $"Corrections are disabled, so nothing was applied. Held change: {changes}."),
            IngestionOutcome.Ignored => (
                classification.IgnoredReason,
                $"Stale: as_of is earlier than the latest version ({compared.AsOf.ToString("O", CultureInfo.InvariantCulture)}). " +
                "Nothing was changed."),
            _ => throw new InvalidOperationException($"Outcome {classification.Outcome} must be applied.")
        };

        var entry = CreateEntry(message, command.ExternalRef, command.AsOf, classification.Outcome, reason);
        await tradeStore.SaveAsync(entry, cancellationToken);

        long? matchedVersionId = classification.Outcome is IngestionOutcome.Duplicate or IngestionOutcome.Conflict
            ? compared.TradeVersionId
            : null;

        if (held)
        {
            logger.LogWarning(
                "Trade {ExternalRef} {Outcome}: correction held because corrections are disabled, ingestion " +
                "{IngestionId}. Old -> new: quantity {OldQuantity} -> {NewQuantity}, price {OldPrice} -> {NewPrice}, " +
                "trade date {OldTradeDate} -> {NewTradeDate}. Changed: {Changes}.",
                command.ExternalRef, entry.Outcome, entry.IngestionId,
                Format(compared.Quantity), Format(command.Quantity),
                Format(compared.Price), Format(command.Price),
                Format(compared.TradeDate), Format(command.TradeDate),
                changes);
        }
        else
        {
            logger.Log(
                classification.Outcome == IngestionOutcome.Conflict ? LogLevel.Warning : LogLevel.Information,
                "Trade {ExternalRef} {Outcome}: version {TradeVersionId}, ingestion {IngestionId}. {Detail}",
                command.ExternalRef, entry.Outcome, matchedVersionId, entry.IngestionId, detail);
        }

        return new TradeIngestionResult(
            entry.Outcome, command.ExternalRef, command.AsOf, matchedVersionId, entry.IngestionId, detail);
    }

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
}
