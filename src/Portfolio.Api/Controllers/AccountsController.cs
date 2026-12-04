using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Portfolio.Api.Contracts;
using Portfolio.Api.Problems;
using Portfolio.Api.Trades;
using Portfolio.Application.Abstractions;

namespace Portfolio.Api.Controllers;

[ApiController]
[Route("api/v1/accounts")]
public sealed class AccountsController(
    IReferenceDataReader referenceData,
    IPortfolioSnapshotReader snapshots) : ControllerBase
{
    /// <summary>The positions and valuation of an account on a business date.</summary>
    [HttpGet("{accountId}/snapshot")]
    [ProducesResponseType(typeof(SnapshotResponse), StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, ProblemResults.ContentType)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ProblemResults.ContentType)]
    public async Task<IActionResult> GetSnapshot(
        string accountId,
        [FromQuery(Name = "date")] string? date,
        [FromQuery(Name = "known_at")] string? knownAt,
        CancellationToken cancellationToken)
    {
        // Bound as text and parsed here, so that the accepted formats are exact and match trade messages.
        var errors = new Dictionary<string, string[]>();

        if (!DateOnly.TryParseExact(
                date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var asOfDate))
        {
            errors["date"] = [string.IsNullOrEmpty(date) ? "date is required (yyyy-MM-dd)." : "date must be a date (yyyy-MM-dd)."];
        }

        DateTime? knownAtUtc = null;

        if (knownAt is not null)
        {
            if (UtcTimestamp.TryRead(knownAt, out var timestamp))
            {
                knownAtUtc = timestamp;

                // If date did not parse, asOfDate is the earliest possible date, so this adds no second error.
                if (timestamp < asOfDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc))
                {
                    errors["known_at"] = ["known_at cannot be earlier than the snapshot date."];
                }
            }
            else
            {
                errors["known_at"] =
                    ["known_at must be an ISO 8601 timestamp, e.g. 2025-03-03T23:59:59Z. Send a '+' offset as %2B."];
            }
        }

        if (errors.Count > 0)
        {
            return ProblemResults.Create(
                HttpContext, StatusCodes.Status400BadRequest, "Invalid snapshot request",
                string.Join(' ', errors.Values.SelectMany(e => e)), new ValidationProblemDetails(errors));
        }

        var account = await referenceData.FindAccountAsync(accountId, cancellationToken);

        if (account is null)
        {
            return ProblemResults.Create(
                HttpContext, StatusCodes.Status404NotFound, "Account not found", $"Unknown account {accountId}.");
        }

        var snapshot = await snapshots.GetSnapshotAsync(account.AccountId, asOfDate, knownAtUtc, cancellationToken);

        return Ok(SnapshotResponse.From(snapshot));
    }
}
