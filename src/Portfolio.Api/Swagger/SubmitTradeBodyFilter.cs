using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Portfolio.Api.Contracts;
using Portfolio.Api.Controllers;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Portfolio.Api.Swagger;

/// <summary>
/// Describes the body of POST /api/v1/trades. Swashbuckle cannot infer it, because the action reads the raw
/// body, and without it Swagger UI offers nowhere to type a message.
/// </summary>
internal sealed class SubmitTradeBodyFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType != typeof(TradesController)
            || context.MethodInfo.Name != nameof(TradesController.Submit))
        {
            return;
        }

        operation.RequestBody = new OpenApiRequestBody
        {
            Required = true,
            Content =
            {
                ["application/json"] = new OpenApiMediaType
                {
                    Schema = context.SchemaGenerator.GenerateSchema(typeof(SubmitTradeRequest), context.SchemaRepository),
                    Example = Example()
                }
            }
        };
    }

    private static OpenApiObject Example() => new()
    {
        ["external_ref"] = new OpenApiString("TRX-1001"),
        ["account_id"] = new OpenApiString("ACC-001"),
        ["instrument"] = new OpenApiObject
        {
            ["isin"] = new OpenApiString("US0378331005"),
            ["symbol"] = new OpenApiString("AAPL")
        },
        ["side"] = new OpenApiString("BUY"),
        ["quantity"] = new OpenApiInteger(120),
        ["price"] = new OpenApiDouble(185.40),
        ["trade_date"] = new OpenApiString("2025-03-01"),
        ["as_of"] = new OpenApiString("2025-03-01T10:15:00Z")
    };
}
