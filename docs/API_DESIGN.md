# API design

Covers Task 1: trade ingestion, the portfolio snapshot, and operability.
Decisions are marked **[D1]–[D8]** and listed at the end. All were agreed as recommended on 2026-12-03.

## Conventions
- Base path **`/api/v1`**. Versioning in the URL is simple and visible.
- JSON in **snake_case**, matching the brief's example payloads (`JsonNamingPolicy.SnakeCaseLower`, built into .NET 8).
- Errors are returned as **ProblemDetails** (`application/problem+json`, RFC 9457) with extra fields `outcome`, `ingestion_id`, `correlation_id` where relevant.
- **Correlation ID**: taken from the `X-Correlation-Id` request header if present, otherwise generated. Returned in the response header, added to every log line, and stored in IngestionLog. A header that can't be used (over 64 characters, or containing control or non-ASCII characters) is replaced by a generated ID and a warning is logged; the request is still processed (decided 2026-12-03).
- **Monetary amounts are rounded to 2 decimals in responses** (MidpointRounding.AwayFromZero); see [D3].
- Swagger UI at `/swagger` (Development).

---

## 1. Submit a trade
`POST /api/v1/trades`

**Request**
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

**Validation (400)**: all fields required except `instrument.symbol`; `side` is BUY or SELL (case-insensitive); `quantity` > 0; `price` > 0; `isin` is 12 characters; `external_ref` ≤ 50 and `account_id` ≤ 20 characters; `trade_date` is a date; `as_of` is a timestamp (no zone = UTC, offset = converted to UTC). `quantity` and `price` must fit `decimal(19,6)` exactly: more than 6 decimal places or more than 13 digits before the point is rejected, never rounded (decided 2026-12-03).

**Reference checks (422)**: the account and the ISIN must exist. Symbol is informational only; if it differs from the stored symbol, log a warning but don't reject [D6].

**Processing**
1. Every message, including invalid ones, gets one IngestionLog row with its raw payload [D5].
2. Look up the latest version for `external_ref` and classify (pure Domain function):

| Situation | Outcome | HTTP | Stored |
|---|---|---|---|
| No version exists | `Accepted` | 201 Created | TradeVersion + log |
| Later `as_of` than latest, flag **on** | `Correction` | 200 OK | TradeVersion + log |
| Later `as_of` than latest, flag **off** | `Ignored` ("Corrections disabled") | 200 OK | log only (payload kept for replay) |
| Same `as_of` as an existing version, same hash | `Duplicate` | 200 OK | log only |
| Same `as_of` as an existing version, different hash | `Conflict` | 409 Conflict | log only |
| Earlier `as_of` than latest | `Ignored` ("Stale") | 200 OK | log only |
| Invalid input | `Rejected` | 400 | log only |
| Unknown account / ISIN | `Rejected` | 422 | log only |
| Lock on `external_ref` not free in time (see 4) | `Rejected` ("Timed out waiting...") | 503 Service Unavailable | log only; the sender can retry |

3. TradeVersion and IngestionLog rows are written in **one transaction**.
4. **Race condition**: messages for one `external_ref` take turns. Reading the versions, classifying and writing run in one transaction that holds an exclusive application lock (`sp_getapplock`, resource `trade:` + `external_ref` upper-cased with trailing spaces removed, owned by the transaction). Without it, simultaneous messages with different `as_of` could all be stored, including a correction while the flag is off.
   - The wait is limited to 5 seconds. On timeout nothing is applied: 503, a warning, and an IngestionLog row with Outcome `Rejected` and a reason that says it timed out (decided 2026-12-03).
   - Messages rejected by validation or the reference checks don't take the lock.
   - **Backstop**: the unique (ExternalRef, AsOf) index still refuses a second identical version from anything that writes without the lock (SQL error 2601/2627); the service catches that and re-classifies (`Duplicate` or `Conflict`). The database is the final guard.
5. PayloadHash is computed from the **stored** AccountId and ISIN (canonical casing), not the incoming text.
6. Oversell (SELL larger than the holding) is accepted, with a warning logged.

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
For 409/422/400 the same fields are in a ProblemDetails body (`message` is its `detail`).

`trade_version_id` is the version created (Accepted, Correction) or the stored version with the same `as_of` (Duplicate, Conflict), so a retry gets the same ID. It is null for Ignored and Rejected (decided 2026-12-03). The IngestionLog column is still set only when a version is created.

## 2. Portfolio snapshot
`GET /api/v1/accounts/{accountId}/snapshot?date=2025-03-05&known_at=2025-03-03T23:59:59Z`

- `date` **required** (the business date). `known_at` optional (default: now).
- Implemented by calling the Task 2 stored procedure `usp_GetPortfolioSnapshot` [D2]. One source of truth for snapshot logic.
- 404 if the account doesn't exist; 400 if `date` is missing or invalid.

**Response (200)**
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
Totals are taken from the procedure's ACCOUNT row (calculated at full precision) and rounded once, never summed from rounded lines. Unpriced positions have `null` price, market value and P/L.

## 3. Trade audit trail [D4]
`GET /api/v1/trades/{externalRef}`

Returns every stored version (oldest first) and every IngestionLog entry for that reference, so the demo can show the history behind a number. 404 if the reference has never been seen.

Fields (decided 2026-12-03), values as stored:
- `versions`: `trade_version_id`, `as_of`, `account_id`, `isin`, `symbol`, `side`, `quantity`, `price`, `trade_date`, `received_at_utc`.
- `ingestion_log`: `ingestion_id`, `outcome`, `as_of`, `trade_version_id`, `rejection_reason`, `correlation_id`, `received_at_utc`, `payload_json` (the raw message). There is no authentication, so anyone who can call the API can read the payloads; note in SOLUTION.md.
- Seeded trades have versions but no log entries; a reference with only rejected messages has log entries but no versions. Both return 200.

## 4. Health
`GET /health` [D8]: ASP.NET Core health checks, including a database check. For load balancers and monitoring.

---

## Where the code goes
| Project | Contains |
|---|---|
| **Domain** | Entities, enums, `TradePayloadHash`, **`TradeVersionClassifier`**: a pure function (latest version + incoming + flag state -> outcome). Unit-testable without a database. |
| **Application** | `TradeIngestionService` (the use case: validate, look up, classify, persist, log), `SubmitTradeCommand` / result types, and **narrow interfaces** it needs, e.g. `ITradeStore`, `IReferenceDataReader`, `IPortfolioSnapshotReader` [D7]. No EF dependency. |
| **Infrastructure** | EF implementations of those interfaces; snapshot reader calling the procedure with `Database.SqlQuery<T>` (EF Core 8). Unique-index violation detection. |
| **Api** | Controllers [D1], request/response DTOs, validation, ProblemDetails mapping, correlation-ID middleware, Serilog setup, FeatureManagement registration, health checks, Swagger. |

## Logging (Serilog)
- Console sink: readable in Development, compact JSON (`CompactJsonFormatter`) otherwise, ready for a log platform.
- `UseSerilogRequestLogging()` for one summary line per HTTP request. It is logged as Error for a 500 and as Warning for a 503, which is expected and retryable.
- Enriched with `CorrelationId`, plus `ExternalRef`, `AccountId`, `AsOf`, `Outcome`, `TradeVersionId`, `IngestionId` on ingestion events.
- Levels: Accepted/Correction/Duplicate/Ignored = Information; Conflict, Rejected, oversell, symbol mismatch, held correction = Warning; unexpected exceptions = Error.
- Startup log line with the `TradeCorrections` flag state.
- The full payload is **not** logged (it's in IngestionLog), to keep logs small and avoid leaking data.

## Out of scope (note in SOLUTION.md)
Authentication (see Security in PLAN.md), batch submission, asynchronous processing via a queue, replaying held corrections, per-account flag targeting, cash and FX.

---

## Decisions (agreed 2026-12-03, all as recommended)
| # | Question | Decision |
|---|---|---|
| D1 | Controllers or minimal APIs? | **Controllers**: already in the template, familiar to reviewers, and the JD asks for ASP.NET MVC experience. |
| D2 | Snapshot endpoint calls the stored procedure, or its own LINQ? | **Call the procedure**: one source of truth, guaranteed identical to Task 2. |
| D3 | Which values are rounded to 2 decimals? | **Market value, cost, unrealised P/L, unit cost and totals.** Quantity and price returned as stored (they are inputs, not calculated money). |
| D4 | Include the audit-trail endpoint? | **Yes**: small, and it makes the audit trail visible in the demo. |
| D5 | Log malformed messages (e.g. bad JSON) to IngestionLog? | **Yes**: read the raw body first, so *every* message is recorded, as the data model already allows. |
| D6 | Symbol differs from the stored symbol? | **Log a warning, don't reject**: the ISIN is the identifier. |
| D7 | How Application reaches data | **Narrow interfaces** defined in Application, implemented in Infrastructure; keeps EF out of the use case. |
| D8 | Health endpoint? | **Yes**: one line of setup, standard for production services. |
