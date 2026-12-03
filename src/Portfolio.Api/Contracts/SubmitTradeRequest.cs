namespace Portfolio.Api.Contracts;

/// <summary>
/// The shape of a trade message. Used to describe the request in Swagger only: the body is read as raw text,
/// so that every message can be logged, and parsed by <see cref="Trades.TradeRequestParser"/>.
/// </summary>
public sealed record SubmitTradeRequest(
    string ExternalRef,
    string AccountId,
    InstrumentRequest Instrument,
    string Side,
    decimal Quantity,
    decimal Price,
    DateOnly TradeDate,
    DateTime AsOf);

public sealed record InstrumentRequest(string Isin, string? Symbol);
