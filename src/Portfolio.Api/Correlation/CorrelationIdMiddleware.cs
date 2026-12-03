using Serilog.Context;

namespace Portfolio.Api.Correlation;

/// <summary>
/// Takes the correlation ID from the X-Correlation-Id request header, or generates one. It is returned in the
/// response header, added to every log line of the request and stored in the ingestion log.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";

    private const string ItemKey = "CorrelationId";

    // The size of IngestionLog.CorrelationId.
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var received = context.Request.Headers[HeaderName].ToString();
        var usable = IsUsable(received);
        var correlationId = usable ? received : Guid.NewGuid().ToString();

        context.Items[ItemKey] = correlationId;

        // Set when the response starts, so that it survives the exception handler clearing the headers.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty(ItemKey, correlationId))
        {
            if (!usable && !string.IsNullOrWhiteSpace(received))
            {
                // The value itself is not logged: it is untrusted and unbounded.
                logger.LogWarning(
                    "Unusable {Header} header ignored ({Length} characters); generated {CorrelationId}.",
                    HeaderName, received.Length, correlationId);
            }

            await next(context);
        }
    }

    public static string Get(HttpContext context) => context.Items[ItemKey] as string ?? context.TraceIdentifier;

    // Printable ASCII only: control and non-ASCII characters cannot be returned in a response header.
    private static bool IsUsable(string value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length <= MaxLength
        && value.All(c => c is >= ' ' and <= '~');
}
