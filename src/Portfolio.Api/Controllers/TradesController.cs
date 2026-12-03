using System.Text;
using Microsoft.AspNetCore.Mvc;
using Portfolio.Api.Contracts;
using Portfolio.Api.Correlation;
using Portfolio.Api.Trades;
using Portfolio.Application.Trades;
using Portfolio.Domain.Enums;

namespace Portfolio.Api.Controllers;

[ApiController]
[Route("api/v1/trades")]
public sealed class TradesController(TradeIngestionService ingestion) : ControllerBase
{
    private const string ProblemContentType = "application/problem+json";

    /// <summary>Submits a trade message from the administration system.</summary>
    // The body is not model bound: it is read as raw text, so that invalid messages are logged too.
    [HttpPost]
    [ProducesResponseType(typeof(SubmitTradeResponse), StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType(typeof(SubmitTradeResponse), StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, ProblemContentType)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, ProblemContentType)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, ProblemContentType)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, ProblemContentType)]
    public async Task<IActionResult> Submit(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var payload = await reader.ReadToEndAsync(cancellationToken);

        var message = new IncomingMessage(payload, CorrelationIdMiddleware.Get(HttpContext));
        var request = TradeRequestParser.Parse(payload);

        if (request.Command is null)
        {
            var reason = string.Join(' ', request.Errors.Values.SelectMany(e => e));
            var rejected = await ingestion.RejectAsync(
                message, request.ExternalRef, request.AsOf, reason, cancellationToken);

            return Problem(
                new ValidationProblemDetails(request.Errors.ToDictionary()),
                StatusCodes.Status400BadRequest, "Invalid trade message", rejected, message.CorrelationId);
        }

        var result = await ingestion.SubmitAsync(request.Command, message, cancellationToken);

        return result.Outcome switch
        {
            IngestionOutcome.Accepted => Success(StatusCodes.Status201Created, result, message.CorrelationId),
            IngestionOutcome.Correction or IngestionOutcome.Duplicate or IngestionOutcome.Ignored =>
                Success(StatusCodes.Status200OK, result, message.CorrelationId),
            IngestionOutcome.Conflict => Problem(
                new ProblemDetails(),
                StatusCodes.Status409Conflict, "Conflicting trade message", result, message.CorrelationId),
            IngestionOutcome.Rejected when result.TimedOut => Problem(
                new ProblemDetails(),
                StatusCodes.Status503ServiceUnavailable, "Trade is busy", result, message.CorrelationId),
            IngestionOutcome.Rejected => Problem(
                new ProblemDetails(),
                StatusCodes.Status422UnprocessableEntity, "Unknown reference data", result, message.CorrelationId),
            _ => throw new InvalidOperationException($"Unknown outcome {result.Outcome}.")
        };
    }

    private ObjectResult Success(int status, TradeIngestionResult result, string correlationId) =>
        StatusCode(status, new SubmitTradeResponse(
            result.Outcome.ToString(),
            result.ExternalRef,
            result.AsOf,
            result.TradeVersionId,
            result.IngestionId,
            correlationId,
            result.Message));

    private static ObjectResult Problem(
        ProblemDetails problem,
        int status,
        string title,
        TradeIngestionResult result,
        string correlationId)
    {
        problem.Status = status;
        problem.Title = title;
        problem.Detail = result.Message;
        problem.Extensions["outcome"] = result.Outcome.ToString();
        problem.Extensions["external_ref"] = result.ExternalRef;
        problem.Extensions["as_of"] = result.AsOf;
        problem.Extensions["trade_version_id"] = result.TradeVersionId;
        problem.Extensions["ingestion_id"] = result.IngestionId;
        problem.Extensions["correlation_id"] = correlationId;

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { ProblemContentType } };
    }
}
