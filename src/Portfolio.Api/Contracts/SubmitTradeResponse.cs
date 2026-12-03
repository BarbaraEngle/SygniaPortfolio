namespace Portfolio.Api.Contracts;

/// <summary>The 200 and 201 body. 400, 409 and 422 carry the same fields in a ProblemDetails body.</summary>
public sealed record SubmitTradeResponse(
    string Outcome,
    string? ExternalRef,
    DateTime? AsOf,
    long? TradeVersionId,
    long IngestionId,
    string CorrelationId,
    string Message);
