using Microsoft.AspNetCore.Mvc;
using Portfolio.Api.Correlation;

namespace Portfolio.Api.Problems;

/// <summary>ProblemDetails results returned by controllers.</summary>
public static class ProblemResults
{
    public const string ContentType = "application/problem+json";

    public static ObjectResult Create(
        HttpContext context,
        int status,
        string title,
        string detail,
        ProblemDetails? problem = null)
    {
        problem ??= new ProblemDetails();
        problem.Status = status;
        problem.Title = title;
        problem.Detail = detail;
        problem.Extensions["correlation_id"] = CorrelationIdMiddleware.Get(context);

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { ContentType } };
    }
}
