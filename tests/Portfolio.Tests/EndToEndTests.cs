using System.Net;
using System.Text;
using System.Text.Json;

namespace Portfolio.Tests;

/// <summary>The ACC-001 flow from docs/SEED_DATA.md, with the expected numbers worked out by hand.</summary>
public sealed class EndToEndTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string Trade = """
        {
          "external_ref": "TRX-1001",
          "account_id": "ACC-001",
          "instrument": { "isin": "US0378331005", "symbol": "AAPL" },
          "side": "BUY",
          "quantity": 120,
          "price": 185.40,
          "trade_date": "2025-03-01",
          "as_of": "2025-03-01T10:15:00Z"
        }
        """;

    private const string CorrectedTrade = """
        {
          "external_ref": "TRX-1001",
          "account_id": "ACC-001",
          "instrument": { "isin": "US0378331005", "symbol": "AAPL" },
          "side": "BUY",
          "quantity": 100,
          "price": 185.40,
          "trade_date": "2025-03-01",
          "as_of": "2025-03-01T14:00:00Z"
        }
        """;

    private const string SnapshotUrl = "/api/v1/accounts/ACC-001/snapshot?date=2025-03-01";

    [Fact]
    public async Task Resend_is_not_applied_twice_and_correction_updates_snapshot_with_audit_trail()
    {
        using var client = fixture.CreateClient();

        // 1. A new trade is accepted.
        var accepted = await PostTradeAsync(client, Trade, HttpStatusCode.Created);

        Assert.Equal("Accepted", Text(accepted, "outcome"));
        var firstVersionId = accepted.GetProperty("trade_version_id").GetInt64();

        // 2. The identical message again is recognised, and points at the version already stored.
        var duplicate = await PostTradeAsync(client, Trade, HttpStatusCode.OK);

        Assert.Equal("Duplicate", Text(duplicate, "outcome"));
        Assert.Equal(firstVersionId, duplicate.GetProperty("trade_version_id").GetInt64());

        // 3. A later as_of with a different quantity is a correction.
        var correction = await PostTradeAsync(client, CorrectedTrade, HttpStatusCode.OK);

        Assert.Equal("Correction", Text(correction, "outcome"));

        // 4. The snapshot counts the trade once, at the corrected quantity.
        var snapshot = await GetAsync(client, SnapshotUrl);

        var position = Assert.Single(snapshot.GetProperty("positions").EnumerateArray());
        Assert.Equal("AAPL", Text(position, "symbol"));
        Assert.Equal(100m, Number(position, "quantity"));
        Assert.Equal(185.40m, Number(position, "unit_cost"));
        Assert.Equal(186.00m, Number(position, "price"));
        Assert.Equal(18600.00m, Number(position, "market_value"));
        Assert.Equal(18540.00m, Number(position, "cost"));
        Assert.Equal(60.00m, Number(position, "unrealised_pnl"));

        var totals = snapshot.GetProperty("totals");
        Assert.Equal(18600.00m, Number(totals, "market_value"));
        Assert.Equal(18540.00m, Number(totals, "cost"));
        Assert.Equal(60.00m, Number(totals, "unrealised_pnl"));
        Assert.Equal(0, totals.GetProperty("unpriced_position_count").GetInt32());

        // 5. As known before the correction arrived, the snapshot still shows the original quantity.
        var before = await GetAsync(client, SnapshotUrl + "&known_at=2025-03-01T12:00:00Z");

        var original = Assert.Single(before.GetProperty("positions").EnumerateArray());
        Assert.Equal(120m, Number(original, "quantity"));
        Assert.Equal(22320.00m, Number(original, "market_value"));
        Assert.Equal(22248.00m, Number(original, "cost"));
        Assert.Equal(72.00m, Number(original, "unrealised_pnl"));

        // 6. The audit trail keeps both versions, and one log entry for each of the three messages.
        var audit = await GetAsync(client, "/api/v1/trades/TRX-1001");

        Assert.Equal(
            [120m, 100m],
            audit.GetProperty("versions").EnumerateArray().Select(v => Number(v, "quantity")));
        Assert.Equal(
            ["Accepted", "Duplicate", "Correction"],
            audit.GetProperty("ingestion_log").EnumerateArray().Select(e => Text(e, "outcome")));
    }

    private static async Task<JsonElement> PostTradeAsync(HttpClient client, string json, HttpStatusCode expected)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/v1/trades", content);

        return await ReadAsync(response, expected);
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);

        return await ReadAsync(response, HttpStatusCode.OK);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();

        // The body is in the failure message, so that a wrong status explains itself.
        Assert.True(expected == response.StatusCode, $"Expected {expected}, got {response.StatusCode}: {body}");

        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    private static decimal Number(JsonElement element, string name) => element.GetProperty(name).GetDecimal();
}
