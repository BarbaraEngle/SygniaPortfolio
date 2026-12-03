using Portfolio.Domain.Entities;
using Portfolio.Domain.Enums;
using Portfolio.Domain.Trades;

namespace Portfolio.Infrastructure.Persistence.Seed;

/// <summary>
/// Reference data and trade history loaded by migration. The values and the expected snapshot results
/// are in docs/SEED_DATA.md. ACC-001 is left empty for the demo and the end-to-end test.
/// Seeded trade versions bypass ingestion, so they have no IngestionLog rows.
/// </summary>
internal static class PortfolioSeed
{
    private const string DemoAccountId = "ACC-001";
    private const string SeededAccountId = "ACC-002";

    private static readonly Instrument Aapl = new()
    {
        InstrumentId = 1, Isin = "US0378331005", Symbol = "AAPL", Currency = "USD"
    };

    private static readonly Instrument Msft = new()
    {
        InstrumentId = 2, Isin = "US5949181045", Symbol = "MSFT", Currency = "USD"
    };

    public static Account[] Accounts =>
    [
        new() { AccountId = DemoAccountId, Name = "Demo Investor", BaseCurrency = "USD" },
        new() { AccountId = SeededAccountId, Name = "Seeded Investor", BaseCurrency = "USD" }
    ];

    public static Instrument[] Instruments => [Aapl, Msft];

    // The gaps are deliberate, to exercise "latest price on or before the date".
    public static InstrumentPrice[] Prices =>
    [
        Price(Aapl, new DateOnly(2025, 3, 1), 186.00m),
        Price(Aapl, new DateOnly(2025, 3, 3), 190.00m),
        Price(Aapl, new DateOnly(2025, 3, 5), 188.00m),
        Price(Msft, new DateOnly(2025, 3, 1), 400.00m),
        Price(Msft, new DateOnly(2025, 3, 4), 410.00m)
    ];

    public static TradeVersion[] TradeVersions =>
    [
        Trade(1, "TRX-2001", TradeSide.Buy, Aapl, 100m, 180.00m, new DateOnly(2025, 3, 1), Utc(3, 1, 9)),
        Trade(2, "TRX-2002", TradeSide.Buy, Aapl, 50m, 190.00m, new DateOnly(2025, 3, 3), Utc(3, 3, 9)),
        // Correction of TRX-2002: quantity 50 to 60.
        Trade(3, "TRX-2002", TradeSide.Buy, Aapl, 60m, 190.00m, new DateOnly(2025, 3, 3), Utc(3, 4, 12)),
        Trade(4, "TRX-2003", TradeSide.Buy, Msft, 20m, 395.00m, new DateOnly(2025, 3, 2), Utc(3, 2, 10)),
        Trade(5, "TRX-2004", TradeSide.Sell, Aapl, 30m, 192.00m, new DateOnly(2025, 3, 4), Utc(3, 4, 10)),
        // Late-arriving: traded on 3 March, only issued on 5 March.
        Trade(6, "TRX-2005", TradeSide.Buy, Msft, 10m, 405.00m, new DateOnly(2025, 3, 3), Utc(3, 5, 8)),
        Trade(7, "TRX-2006", TradeSide.Buy, Aapl, 40m, 185.00m, new DateOnly(2025, 3, 2), Utc(3, 2, 12)),
        // Correction of TRX-2006: trade date 2 March to 6 March.
        Trade(8, "TRX-2006", TradeSide.Buy, Aapl, 40m, 185.00m, new DateOnly(2025, 3, 6), Utc(3, 4, 15))
    ];

    private static InstrumentPrice Price(Instrument instrument, DateOnly date, decimal price) =>
        new() { InstrumentId = instrument.InstrumentId, PriceDate = date, Price = price };

    private static TradeVersion Trade(
        long tradeVersionId,
        string externalRef,
        TradeSide side,
        Instrument instrument,
        decimal quantity,
        decimal price,
        DateOnly tradeDate,
        DateTime asOf) => new()
    {
        TradeVersionId = tradeVersionId,
        ExternalRef = externalRef,
        AsOf = asOf,
        AccountId = SeededAccountId,
        InstrumentId = instrument.InstrumentId,
        Side = side,
        Quantity = quantity,
        Price = price,
        TradeDate = tradeDate,
        PayloadHash = TradePayloadHash.Compute(SeededAccountId, instrument.Isin, side, quantity, price, tradeDate),
        ReceivedAtUtc = asOf.AddMinutes(1)
    };

    private static DateTime Utc(int month, int day, int hour) =>
        new(2025, month, day, hour, 0, 0, DateTimeKind.Utc);
}
