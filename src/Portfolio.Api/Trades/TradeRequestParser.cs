using System.Globalization;
using System.Text.Json;
using Portfolio.Application.Trades;
using Portfolio.Domain.Enums;

namespace Portfolio.Api.Trades;

/// <summary>The result of parsing and validating a raw request body.</summary>
/// <param name="Command">Set only if the message is valid.</param>
/// <param name="ExternalRef">Set whenever it could be read and used, even if the message is invalid.</param>
/// <param name="AsOf">Set whenever it could be read, even if the message is invalid. UTC.</param>
/// <param name="Errors">Validation errors by field name; empty if the message is valid.</param>
public sealed record ParsedTradeRequest(
    SubmitTradeCommand? Command,
    string? ExternalRef,
    DateTime? AsOf,
    IReadOnlyDictionary<string, string[]> Errors);

/// <summary>
/// Parses a trade message field by field, so that all errors are reported together and the external reference
/// and as_of of an invalid message can still be logged.
/// </summary>
public static class TradeRequestParser
{
    private const int MaxExternalRefLength = 50;
    private const int MaxAccountIdLength = 20;
    private const int IsinLength = 12;

    // Quantity and price are stored as decimal(19,6).
    private const int MaxDecimalPlaces = 6;
    private const decimal ExclusiveMaximum = 10_000_000_000_000m;

    private const string BodyField = "body";

    public static ParsedTradeRequest Parse(string payload)
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(payload);
        }
        catch (JsonException)
        {
            return InvalidBody("The request body is not valid JSON.");
        }

        using (document)
        {
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? ParseObject(document.RootElement)
                : InvalidBody("The request body must be a JSON object.");
        }
    }

    private static ParsedTradeRequest InvalidBody(string error) =>
        new(null, null, null, new Dictionary<string, string[]> { [BodyField] = [error] });

    private static ParsedTradeRequest ParseObject(JsonElement root)
    {
        var errors = new Dictionary<string, string[]>();

        var externalRef = ReadString(root, "external_ref", "external_ref", MaxExternalRefLength, errors);
        var accountId = ReadString(root, "account_id", "account_id", MaxAccountIdLength, errors);
        var (isin, symbol) = ReadInstrument(root, errors);
        var side = ReadSide(root, errors);
        var quantity = ReadPositiveDecimal(root, "quantity", errors);
        var price = ReadPositiveDecimal(root, "price", errors);
        var tradeDate = ReadDate(root, "trade_date", errors);
        var asOf = ReadTimestamp(root, "as_of", errors);

        var command = errors.Count == 0
            ? new SubmitTradeCommand(
                externalRef!, accountId!, isin!, symbol, side!.Value,
                quantity!.Value, price!.Value, tradeDate!.Value, asOf!.Value)
            : null;

        return new ParsedTradeRequest(command, externalRef, asOf, errors);
    }

    private static (string? Isin, string? Symbol) ReadInstrument(JsonElement root, Dictionary<string, string[]> errors)
    {
        if (!TryGetValue(root, "instrument", out var instrument))
        {
            errors["instrument"] = ["instrument is required."];
            return default;
        }

        if (instrument.ValueKind != JsonValueKind.Object)
        {
            errors["instrument"] = ["instrument must be an object."];
            return default;
        }

        var isin = ReadString(instrument, "isin", "instrument.isin", IsinLength, errors);

        if (isin is { Length: < IsinLength })
        {
            errors["instrument.isin"] = [$"instrument.isin must be {IsinLength} characters."];
            isin = null;
        }

        string? symbol = null;

        if (TryGetValue(instrument, "symbol", out var value) && !TryGetString(value, out symbol))
        {
            errors["instrument.symbol"] = ["instrument.symbol must be a string."];
        }

        return (isin, symbol);
    }

    /// <summary>Reads a required string. Returns null, with an error, if it cannot be used.</summary>
    private static string? ReadString(
        JsonElement parent,
        string property,
        string field,
        int maxLength,
        Dictionary<string, string[]> errors)
    {
        if (!TryGetValue(parent, property, out var value))
        {
            errors[field] = [$"{field} is required."];
        }
        else if (!TryGetString(value, out var text))
        {
            errors[field] = [$"{field} must be a string."];
        }
        else if (string.IsNullOrWhiteSpace(text))
        {
            errors[field] = [$"{field} is required."];
        }
        else if (text.Length > maxLength)
        {
            errors[field] = [$"{field} must be at most {maxLength} characters."];
        }
        else
        {
            return text;
        }

        return null;
    }

    private static TradeSide? ReadSide(JsonElement root, Dictionary<string, string[]> errors)
    {
        if (!TryGetValue(root, "side", out var value))
        {
            errors["side"] = ["side is required."];
            return null;
        }

        TryGetString(value, out var text);

        if (string.Equals(text, "BUY", StringComparison.OrdinalIgnoreCase))
        {
            return TradeSide.Buy;
        }

        if (string.Equals(text, "SELL", StringComparison.OrdinalIgnoreCase))
        {
            return TradeSide.Sell;
        }

        errors["side"] = ["side must be BUY or SELL."];
        return null;
    }

    private static decimal? ReadPositiveDecimal(JsonElement root, string field, Dictionary<string, string[]> errors)
    {
        if (!TryGetValue(root, field, out var value))
        {
            errors[field] = [$"{field} is required."];
        }
        else if (value.ValueKind != JsonValueKind.Number)
        {
            errors[field] = [$"{field} must be a number."];
        }
        else if (!value.TryGetDecimal(out var number) || number >= ExclusiveMaximum)
        {
            errors[field] = [$"{field} is too large: at most 13 digits before the decimal point."];
        }
        else if (number <= 0)
        {
            errors[field] = [$"{field} must be greater than 0."];
        }
        else if (decimal.Round(number, MaxDecimalPlaces) != number)
        {
            errors[field] = [$"{field} must have at most {MaxDecimalPlaces} decimal places."];
        }
        else
        {
            return number;
        }

        return null;
    }

    private static DateOnly? ReadDate(JsonElement root, string field, Dictionary<string, string[]> errors)
    {
        if (!TryGetValue(root, field, out var value))
        {
            errors[field] = [$"{field} is required."];
            return null;
        }

        if (TryGetString(value, out var text)
            && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        errors[field] = [$"{field} must be a date (yyyy-MM-dd)."];
        return null;
    }

    private static DateTime? ReadTimestamp(JsonElement root, string field, Dictionary<string, string[]> errors)
    {
        if (!TryGetValue(root, field, out var value))
        {
            errors[field] = [$"{field} is required."];
            return null;
        }

        // Parsed as DateTime, not DateTimeOffset, which would give a value with no zone the server's offset.
        // The 'T' check refuses a date on its own, which is not a timestamp.
        if (TryGetString(value, out var text) && text!.Contains('T') && value.TryGetDateTime(out var timestamp))
        {
            return UtcTimestamp.Normalise(timestamp);
        }

        errors[field] = [$"{field} must be an ISO 8601 timestamp, e.g. 2025-03-01T10:15:00Z."];
        return null;
    }

    /// <summary>False if the property is missing or null.</summary>
    private static bool TryGetValue(JsonElement parent, string property, out JsonElement value) =>
        parent.TryGetProperty(property, out value) && value.ValueKind != JsonValueKind.Null;

    private static bool TryGetString(JsonElement value, out string? text)
    {
        text = null;

        if (value.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        try
        {
            text = value.GetString();
            return true;
        }
        catch (InvalidOperationException)
        {
            // An escaped unpaired surrogate is valid JSON but not a valid string.
            return false;
        }
    }
}
