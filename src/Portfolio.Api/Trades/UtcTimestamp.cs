namespace Portfolio.Api.Trades;

public static class UtcTimestamp
{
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
