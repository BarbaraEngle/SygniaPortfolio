using Microsoft.OpenApi.Models;
using Portfolio.Api.Controllers;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Portfolio.Api.Swagger;

/// <summary>
/// Describes the snapshot query parameters. The action binds them as text and validates them itself, so
/// Swashbuckle cannot tell that date is required or what format either takes.
/// </summary>
internal sealed class SnapshotParametersFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType != typeof(AccountsController)
            || context.MethodInfo.Name != nameof(AccountsController.GetSnapshot))
        {
            return;
        }

        var date = operation.Parameters.Single(p => p.Name == "date");
        date.Required = true;
        date.Description = "Business date, e.g. 2025-03-05.";
        date.Schema.Format = "date";

        var knownAt = operation.Parameters.Single(p => p.Name == "known_at");
        knownAt.Description =
            "Use only trade versions issued by then, e.g. 2025-03-03T23:59:59Z. Not before date (00:00 UTC). Default: now.";
        knownAt.Schema.Format = "date-time";
    }
}
