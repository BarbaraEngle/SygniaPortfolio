using System.Text.Json;

namespace Portfolio.Api.Trades;

public static class UtcTimestamp
{
    /// <summary>
    /// Reads an ISO 8601 timestamp from a JSON string as UTC, so that a trade's as_of and a query's known_at
    /// are read by the same rules. A date on its own is not a timestamp.
    /// </summary>
    public static bool TryRead(JsonElement value, out DateTime timestamp)
    {
        timestamp = default;

        // Parsed as DateTime, not DateTimeOffset, which would give a value with no zone the server's offset.
        if (value.ValueKind != JsonValueKind.String
            || !value.TryGetDateTime(out var parsed)
            || !value.GetString()!.Contains('T'))
        {
            return false;
        }

        timestamp = Normalise(parsed);
        return true;
    }

    /// <summary>Reads a timestamp given as text, such as a query string value.</summary>
    public static bool TryRead(string text, out DateTime timestamp) =>
        TryRead(JsonSerializer.SerializeToElement(text), out timestamp);

    /// <summary>
    /// Converts a timestamp parsed by System.Text.Json as a <see cref="DateTime"/> to UTC. A value with no time
    /// zone is taken to be UTC already; a value with an offset arrives as local time and is converted.
    /// </summary>
    public static DateTime Normalise(DateTime value) => value.Kind switch
    {
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => value
    };
}
