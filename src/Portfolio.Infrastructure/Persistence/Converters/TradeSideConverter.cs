using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Portfolio.Domain.Enums;

namespace Portfolio.Infrastructure.Persistence.Converters;

/// <summary>Stores the side as BUY / SELL.</summary>
internal sealed class TradeSideConverter : ValueConverter<TradeSide, string>
{
    public TradeSideConverter()
        : base(
            side => ToDatabase(side),
            value => FromDatabase(value))
    {
    }

    private static string ToDatabase(TradeSide side) => side switch
    {
        TradeSide.Buy => "BUY",
        TradeSide.Sell => "SELL",
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown trade side.")
    };

    private static TradeSide FromDatabase(string value) => value switch
    {
        "BUY" => TradeSide.Buy,
        "SELL" => TradeSide.Sell,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown trade side.")
    };
}
