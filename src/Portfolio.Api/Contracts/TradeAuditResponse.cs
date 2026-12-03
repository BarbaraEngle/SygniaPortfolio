using Portfolio.Domain.Entities;
using Portfolio.Domain.Enums;

namespace Portfolio.Api.Contracts;

/// <summary>The history behind a trade: every stored version and every message received, oldest first.</summary>
public sealed record TradeAuditResponse(
    string ExternalRef,
    IReadOnlyList<TradeVersionResponse> Versions,
    IReadOnlyList<IngestionLogResponse> IngestionLog);

/// <summary>One stored version, with its values as stored.</summary>
public sealed record TradeVersionResponse(
    long TradeVersionId,
    DateTime AsOf,
    string AccountId,
    string Isin,
    string Symbol,
    string Side,
    decimal Quantity,
    decimal Price,
    DateOnly TradeDate,
    DateTime ReceivedAtUtc)
{
    public static TradeVersionResponse From(TradeVersion version) => new(
        version.TradeVersionId,
        version.AsOf,
        version.AccountId,
        version.Instrument.Isin,
        version.Instrument.Symbol,
        version.Side == TradeSide.Buy ? "BUY" : "SELL",
        version.Quantity,
        version.Price,
        version.TradeDate,
        version.ReceivedAtUtc);
}

/// <summary>One received message and what was done with it.</summary>
/// <param name="PayloadJson">The message exactly as received, which may not be valid JSON.</param>
public sealed record IngestionLogResponse(
    long IngestionId,
    string Outcome,
    DateTime? AsOf,
    long? TradeVersionId,
    string? RejectionReason,
    string CorrelationId,
    DateTime ReceivedAtUtc,
    string PayloadJson)
{
    public static IngestionLogResponse From(IngestionLogEntry entry) => new(
        entry.IngestionId,
        entry.Outcome.ToString(),
        entry.AsOf,
        entry.TradeVersionId,
        entry.RejectionReason,
        entry.CorrelationId,
        entry.ReceivedAtUtc,
        entry.PayloadJson);
}
