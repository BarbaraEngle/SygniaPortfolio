using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Portfolio.Domain.Enums;

namespace Portfolio.Domain.Trades;

/// <summary>
/// SHA-256 of a trade's business fields, used to tell a re-send (same hash) from a conflict (different hash).
/// </summary>
public static class TradePayloadHash
{
    // One '#' for each of the 28 decimal places a decimal can hold, so no value is ever rounded.
    private const string DecimalFormat = "0.############################";

    /// <summary>
    /// Hashes the normalised values, not the raw message, so differences in formatting do not matter.
    /// The fields are joined with '|' in this order and encoded as UTF-8:
    /// <list type="number">
    /// <item><description>AccountId, as given.</description></item>
    /// <item><description>ISIN, upper case.</description></item>
    /// <item><description>Side, as BUY or SELL.</description></item>
    /// <item><description>Quantity, invariant culture with no trailing zeros (120 and 120.00 are both "120").</description></item>
    /// <item><description>Price, formatted like quantity.</description></item>
    /// <item><description>Trade date, as yyyy-MM-dd.</description></item>
    /// </list>
    /// Changing any of these rules changes the hash of trades already stored.
    /// </summary>
    /// <returns>The 32-byte hash.</returns>
    public static byte[] Compute(
        string accountId,
        string isin,
        TradeSide side,
        decimal quantity,
        decimal price,
        DateOnly tradeDate)
    {
        var normalised = string.Join('|',
            accountId,
            isin.ToUpperInvariant(),
            FormatSide(side),
            FormatDecimal(quantity),
            FormatDecimal(price),
            tradeDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return SHA256.HashData(Encoding.UTF8.GetBytes(normalised));
    }

    private static string FormatSide(TradeSide side) => side switch
    {
        TradeSide.Buy => "BUY",
        TradeSide.Sell => "SELL",
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown trade side.")
    };

    private static string FormatDecimal(decimal value) =>
        value.ToString(DecimalFormat, CultureInfo.InvariantCulture);
}
