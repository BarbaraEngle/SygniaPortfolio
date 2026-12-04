using System.Text;
using Microsoft.AspNetCore.Mvc;
using Portfolio.Api.Contracts;
using Portfolio.Api.Correlation;
using Portfolio.Api.Problems;
using Portfolio.Api.Trades;
using Portfolio.Application.Abstractions;
using Portfolio.Application.Trades;
using Portfolio.Domain.Enums;

namespace Portfolio.Api.Controllers;

[ApiController]
[Route("api/v1/trades")]
public sealed class TradesController(TradeIngestionService ingestion, ITradeStore tradeStore) : ControllerBase
{
    /// <summary>The history behind a trade: its stored versions and the messages received for it.</summary>
    [HttpGet("{externalRef}")]
    [ProducesResponseType(typeof(TradeAuditResponse), StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ProblemResults.ContentType)]
    public async Task<IActionResult> GetHistory(string externalRef, CancellationToken cancellationToken)
    {
        var versions = await tradeStore.GetVersionsAsync(externalRef, cancellationToken);
        var log = await tradeStore.GetIngestionLogAsync(externalRef, cancellationToken);

        // A reference with only rejected messages has a log but no versions; a seeded one the reverse.
        if (versions.Count == 0 && log.Count == 0)
        {
            return ProblemResults.Create(
                HttpContext, StatusCodes.Status404NotFound, "Trade not found",
                $"No trade or message with external_ref {externalRef}.");
        }

        return Ok(new TradeAuditResponse(
            // As stored: the lookup ignores case.
            versions.Count > 0 ? versions[0].ExternalRef : log[0].ExternalRef!,
            versions.Select(TradeVersionResponse.From).ToList(),
            log.Select(IngestionLogResponse.From).ToList()));
    }

    /// <summary>Submits a trade message from the administration system.</summary>
    // The body is not model bound: it is read as raw text, so that invalid messages are logged too.
    [HttpPost]
    [ProducesResponseType(typeof(SubmitTradeResponse), StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType(typeof(SubmitTradeResponse), StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, ProblemResults.ContentType)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, ProblemResults.ContentType)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, ProblemResults.ContentType)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, ProblemResults.ContentType)]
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

            return TradeProblem(
                new ValidationProblemDetails(request.Errors.ToDictionary()),
                StatusCodes.Status400BadRequest, "Invalid trade message", rejected);
        }

        var result = await ingestion.SubmitAsync(request.Command, message, cancellationToken);

        return result.Outcome switch
        {
            IngestionOutcome.Accepted => Success(StatusCodes.Status201Created, result, message.CorrelationId),
            IngestionOutcome.Correction or IngestionOutcome.Duplicate or IngestionOutcome.Ignored =>
                Success(StatusCodes.Status200OK, result, message.CorrelationId),
            IngestionOutcome.Conflict => TradeProblem(
                new ProblemDetails(),
                StatusCodes.Status409Conflict, "Conflicting trade message", result),
            IngestionOutcome.Rejected when result.TimedOut => TradeProblem(
                new ProblemDetails(),
                StatusCodes.Status503ServiceUnavailable, "Trade is busy", result),
            IngestionOutcome.Rejected when result.ChangesAccountOrInstrument => TradeProblem(
                new ProblemDetails(),
                StatusCodes.Status422UnprocessableEntity, "Correction not allowed", result),
            IngestionOutcome.Rejected => TradeProblem(
                new ProblemDetails(),
                StatusCodes.Status422UnprocessableEntity, "Unknown reference data", result),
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

    private ObjectResult TradeProblem(ProblemDetails problem, int status, string title, TradeIngestionResult result)
    {
        problem.Extensions["outcome"] = result.Outcome.ToString();
        problem.Extensions["external_ref"] = result.ExternalRef;
        problem.Extensions["as_of"] = result.AsOf;
        problem.Extensions["trade_version_id"] = result.TradeVersionId;
        problem.Extensions["ingestion_id"] = result.IngestionId;

        return ProblemResults.Create(HttpContext, status, title, result.Message, problem);
    }
}
