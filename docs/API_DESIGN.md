# API design

The HTTP contract for Task 1. Why it's designed this way: [SOLUTION.md](../SOLUTION.md) §4–§8.

## Conventions
- Base path `/api/v1`. JSON in **snake_case**, matching the brief's examples.
- Errors are **ProblemDetails** (`application/problem+json`), with `outcome`, `ingestion_id` and `correlation_id` where relevant.
- **Correlation ID**: from the `X-Correlation-Id` header, or generated. Returned in the response, on every log line, and stored in IngestionLog. An unusable header (over 64 characters, control or non-ASCII characters) is replaced and a warning logged.
- **Money is rounded to 2 decimals** (MidpointRounding.AwayFromZero): market value, cost, unrealised P/L, unit cost and totals. Quantity and price are returned as stored.
- Swagger UI at `/swagger` (Development).

## 1. Submit a trade
`POST /api/v1/trades`

```json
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
```

**Validation (400)**
- All fields required except `instrument.symbol`.
- `side`: BUY or SELL (case-insensitive). `quantity` and `price` > 0 and must fit `decimal(19,6)` exactly (more than 6 decimals or 13 digits is rejected, never rounded).
- `isin`: 12 characters. `external_ref` ≤ 50, `account_id` ≤ 20 characters.
- `trade_date`: a date. `as_of`: a timestamp; no zone = UTC, an offset is converted to UTC.

**Reference checks (422)**: the account and ISIN must exist. A different `symbol` from the stored one only logs a warning.

**Outcomes**
| Situation (checked in this order) | Outcome | HTTP | Stored |
|---|---|---|---|
| No version exists | `Accepted` | 201 | version + log |
| Same `as_of` as a stored version, same hash | `Duplicate` | 200 | log |
| Same `as_of` as a stored version, different hash | `Conflict` | 409 | log |
| Later `as_of` than the latest, account or instrument changed (flag on or off) | `Rejected` ("A correction cannot change the account or instrument; send a cancellation and a new trade.") | 422 | log |
| Later `as_of` than the latest, flag on | `Correction` | 200 | version + log |
| Later `as_of` than the latest, flag off | `Ignored` ("Corrections disabled") | 200 | log (payload kept for replay) |
| Earlier `as_of` than the latest | `Ignored` ("Stale") | 200 | log |
| Invalid input, malformed JSON | `Rejected` | 400 | log |
| Unknown account or ISIN | `Rejected` | 422 | log |
| Trade lock not free within 5 s | `Rejected` ("Timed out waiting…") | 503 | log; sender can retry |

**Processing rules**
- Every message gets one IngestionLog row with its raw payload, including malformed ones.
- Read, classify and write run in **one transaction** holding an exclusive lock per `external_ref` (`sp_getapplock`, resource `trade:` + upper-cased `external_ref`). Validation and reference failures don't take the lock.
- A correction cannot change the account or instrument (compared as stored, so letter case doesn't matter): that takes a cancellation and a new trade. Checked before the feature flag.
- The unique (ExternalRef, AsOf) index is the backstop: a duplicate-key error (2601/2627) is caught and re-classified.
- PayloadHash uses the **stored** account ID and ISIN, so letter case doesn't matter.
- An oversell (SELL larger than the holding) is accepted with a warning.

**Response (201/200)**
```json
{
  "outcome": "Correction",
  "external_ref": "TRX-1001",
  "as_of": "2025-03-01T14:00:00Z",
  "trade_version_id": 9,
  "ingestion_id": 42,
  "correlation_id": "0f8c...",
  "message": "Correction applied: quantity 120 -> 100."
}
```
- 400/409/422/503 return the same fields in a ProblemDetails body (`message` becomes `detail`).
- `trade_version_id`: the version created (Accepted, Correction) or the stored version with the same `as_of` (Duplicate, Conflict), so a retry gets the same ID. Null for Ignored and Rejected.

## 2. Portfolio snapshot
`GET /api/v1/accounts/{accountId}/snapshot?date=2025-03-05&known_at=2026-12-03T13:20:00Z`

- `date` required (business date); `known_at` optional (default now, same UTC rules as `as_of`).
- A given `known_at` must not be earlier than the start of `date` (00:00 UTC, after any offset is converted); exactly 00:00 is allowed.
- Calls the stored procedure `usp_GetPortfolioSnapshot`.
- 404 unknown account; 400 missing or invalid `date`, invalid `known_at`, or an earlier one ("known_at cannot be earlier than the snapshot date.").

```json
{
  "account_id": "ACC-002",
  "as_of_date": "2025-03-05",
  "known_at": "2026-12-03T13:20:00Z",
  "base_currency": "USD",
  "positions": [
    {
      "isin": "US0378331005", "symbol": "AAPL",
      "quantity": 130, "unit_cost": 183.75,
      "price": 188.00, "price_date": "2025-03-05",
      "market_value": 24440.00, "cost": 23887.50, "unrealised_pnl": 552.50
    }
  ],
  "totals": {
    "market_value": 36740.00, "cost": 35837.50, "unrealised_pnl": 902.50,
    "unpriced_position_count": 0
  }
}
```
- Totals come from the procedure's ACCOUNT row and are rounded once, never summed from rounded lines.
- A position with no price has null `price`, `market_value` and `unrealised_pnl`.

## 3. Trade audit trail
`GET /api/v1/trades/{externalRef}`: every stored version (oldest first) and every IngestionLog entry for the reference. 404 if never seen.
- `versions`: `trade_version_id`, `as_of`, `account_id`, `isin`, `symbol`, `side`, `quantity`, `price`, `trade_date`, `received_at_utc`.
- `ingestion_log`: `ingestion_id`, `outcome`, `as_of`, `trade_version_id`, `rejection_reason`, `correlation_id`, `received_at_utc`, `payload_json`.
- Seeded trades have versions but no log entries; a reference with only rejected messages has log entries only. Both return 200.

## 4. Health
`GET /health`: 200 Healthy, or 503 when the database is unreachable.

## Design decisions
| # | Decision | Why |
|---|---|---|
| D1 | Controllers, not minimal APIs | Familiar to reviewers; the JD asks for ASP.NET MVC |
| D2 | Snapshot calls the stored procedure | One source of truth with Task 2 |
| D3 | Round money only; quantity and price as stored | They're inputs, not calculated money |
| D4 | Audit-trail endpoint | Makes the audit trail visible |
| D5 | Log malformed messages too | Every message is recorded |
| D6 | Symbol mismatch is a warning | The ISIN is the identifier |
| D7 | Narrow interfaces in Application | Keeps EF out of the use case |
| D8 | Health endpoint | Standard for production services |
