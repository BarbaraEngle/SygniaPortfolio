using Portfolio.Domain.Enums;

namespace Portfolio.Application.Trades;

/// <summary>A message as it arrived, kept for the ingestion log.</summary>
/// <param name="Payload">The raw request body, valid or not.</param>
/// <param name="CorrelationId">Links the ingestion log to the structured logs.</param>
public sealed record IncomingMessage(string Payload, string CorrelationId);

/// <summary>A trade message that has passed input validation.</summary>
/// <param name="AsOf">UTC.</param>
public sealed record SubmitTradeCommand(
    string ExternalRef,
    string AccountId,
    string Isin,
    string? Symbol,
    TradeSide Side,
    decimal Quantity,
    decimal Price,
    DateOnly TradeDate,
    DateTime AsOf);

/// <summary>What was done with a message.</summary>
/// <param name="TradeVersionId">
/// The version created (Accepted, Correction) or the stored version with the same as_of (Duplicate, Conflict).
/// Null for Ignored and Rejected.
/// </param>
public sealed record TradeIngestionResult(
    IngestionOutcome Outcome,
    string? ExternalRef,
    DateTime? AsOf,
    long? TradeVersionId,
    long IngestionId,
    string Message);
