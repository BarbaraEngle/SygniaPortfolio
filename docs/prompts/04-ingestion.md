**04 · Task 1: trade ingestion**

| | |
|---|---|
| Used | 2026-12-03, about 15:25 |
| Written in | Claude chat ([AI_USAGE_LOG.md](../AI_USAGE_LOG.md) entries 055–060) |
| Run by | Claude Code (entries 061, review 062) |
| Purpose | Build POST /api/v1/trades, /health and the cross-cutting parts (logging, correlation ID, ProblemDetails, feature flag) to docs/API_DESIGN.md. |
| Result | All 13 verification cases passed, including real concurrency. Claude Code reported a race with different as_of values, which prompt 04b fixed. |

---
*Original prompt below, unchanged. References to sections of docs/PLAN.md describe that file as it was when the prompt was used.*

# Prompt: Task 1, trade ingestion

Read CLAUDE.md, docs/PLAN.md (Decisions, Security, Assumptions) and **docs/API_DESIGN.md**, which is the agreed spec. Implement section 1 (POST /api/v1/trades), section 4 (/health) and the cross-cutting parts (conventions, logging, feature flag). **Not** the snapshot or audit endpoints yet.

## Build
1. **Cross-cutting (Api)**: Serilog (Serilog.AspNetCore; readable console in Development, CompactJsonFormatter otherwise; UseSerilogRequestLogging), correlation-ID middleware (X-Correlation-Id in/out, pushed to the log context), snake_case JSON, ProblemDetails for errors, Microsoft.FeatureManagement with `"FeatureManagement": { "TradeCorrections": true }` in appsettings.json and the flag state logged at startup, health checks with a database check at /health. Pick package versions compatible with .NET 8.
2. **Domain**: `TradeVersionClassifier`, a pure function: (existing versions for the ExternalRef, incoming as_of + hash, flag state) -> outcome. **Check in this order**:
   1. A version with exactly the same AsOf exists (not necessarily the latest): same hash -> Duplicate, different hash -> Conflict.
   2. AsOf later than the latest version: flag on -> Correction; flag off -> Ignored ("Corrections disabled").
   3. Otherwise (earlier than the latest) -> Ignored ("Stale").
   4. No versions -> Accepted.
   (A re-send of v1 after v2 exists must be Duplicate, not Stale.)
3. **Application**: `TradeIngestionService` + narrow interfaces (e.g. `ITradeStore`, `IReferenceDataReader`). No EF dependency in Application.
4. **Infrastructure**: EF implementations. TradeVersion + IngestionLog written in one transaction. Catch unique-index violations (SQL errors 2601/2627), reload and re-classify (Duplicate/Conflict).
5. **Api**: `TradesController` with POST /api/v1/trades, per the outcome/HTTP table in API_DESIGN.md.

## Traps to avoid
- **Read the raw request body first** and store it in IngestionLog.PayloadJson, so malformed JSON and invalid messages are also logged (Outcome = Rejected, ExternalRef/AsOf null if unreadable).
- **as_of**: bind as `DateTime`, not `DateTimeOffset` (System.Text.Json would apply the server's +02:00 offset to times without a zone). Normalise: Unspecified -> UTC, Local -> ToUniversalTime, Utc -> keep. `trade_date` is `DateOnly`.
- **PayloadHash**: compute with `TradePayloadHash` using the **stored** AccountId and ISIN (canonical casing), not the incoming text.
- **Held corrections** (flag off): log a Warning that says what would have changed (old vs new quantity/price/trade date).
- **Oversell**: if a SELL makes the current holding (latest versions, all trade dates) negative, accept it and log a Warning.
- **Symbol** differs from stored: log a Warning, don't reject.
- Don't log the full payload; it's in IngestionLog.

## Verify
Use a **scratch database**, or reset the Docker database afterwards (`docker compose down -v`, `up -d`, `dotnet ef database update`), because **ACC-001 must be empty** for the demo and test. Show me a table with request, expected and actual (HTTP status, outcome, rows written) for:
1. New TRX-1001 (201 Accepted)
2. Exact re-send (200 Duplicate)
3. Correction with later as_of, quantity 100 (200 Correction)
4. Re-send of the original after the correction (200 Duplicate, not Stale)
5. Earlier as_of, never seen (200 Ignored, Stale)
6. Same as_of as v1, different quantity (409 Conflict)
7. Unknown account (422) and unknown ISIN (422)
8. Invalid: quantity 0, side "HOLD" (400)
9. Malformed JSON (400, still logged with payload)
10. Flag off (edit appsettings while running): later as_of (200 Ignored, "Corrections disabled", nothing applied), then flag back on
11. as_of with no zone (stored as the same clock time in UTC) and with +02:00 (converted, e.g. 12:15+02:00 -> 10:15Z)
12. Lowercase `acc-001` re-send of an accepted trade (Duplicate, not Conflict)
13. Two identical requests sent at the same time (one Accepted, one Duplicate)

Also show a sample of the log output for a Correction and a Conflict, and the /health response.

Then: add an entry to AI_USAGE.md (read the last entry number first), suggest a commit message, and stop any process you started.
