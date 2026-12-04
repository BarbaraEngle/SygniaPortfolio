**06 · End-to-end test**

| | |
|---|---|
| Used | 2026-12-03, about 16:08 |
| Written in | Claude chat ([AI_USAGE_LOG.md](../AI_USAGE_LOG.md) entry 066) |
| Run by | Claude Code (entries 067, review 068) |
| Purpose | Write the one automated test: submit, re-send, correct, snapshot, snapshot known before the correction, audit trail, on a real SQL Server. |
| Result | Test passes (22–35 s); proven to fail when the classifier was deliberately broken. |

---
*Original prompt below, unchanged. References to sections of docs/PLAN.md describe that file as it was when the prompt was used.*

# Prompt: the end-to-end test

Read CLAUDE.md, docs/API_DESIGN.md and docs/SEED_DATA.md ("ACC-001 demo / end-to-end test"). Write the one automated test the brief requires in `tests/Portfolio.Tests`.

## Setup
- Packages: `Microsoft.AspNetCore.Mvc.Testing` (8.x), `Testcontainers.MsSql`, and update xUnit, the xUnit runner and Microsoft.NET.Test.Sdk to current versions compatible with .NET 8. Use plain xUnit `Assert`, **not FluentAssertions** (its newer versions need a commercial licence).
- `WebApplicationFactory<Program>` (add `public partial class Program;` to the Api if needed).
- An xUnit fixture (`IAsyncLifetime`) that starts a SQL Server container (`mcr.microsoft.com/mssql/server:2022-latest`), points `ConnectionStrings:Portfolio` at it, runs **the real migrations** (schema, seed data and the stored procedure), and disposes it afterwards. Run the app in a non-Development environment (e.g. "Testing") so appsettings.Development.json isn't used, and set `FeatureManagement:TradeCorrections = true` explicitly.

## The test
One test method with a descriptive name (e.g. `Resend_is_not_applied_twice_and_correction_updates_snapshot_with_audit_trail`), with comments marking each step:
1. POST TRX-1001, ACC-001, BUY 120 AAPL @ 185.40, trade_date 2025-03-01, as_of 2025-03-01T10:15:00Z: **201**, outcome Accepted; keep trade_version_id.
2. POST the identical message: **200**, outcome Duplicate, same trade_version_id.
3. POST TRX-1001 with quantity 100, as_of 2025-03-01T14:00:00Z: **200**, outcome Correction.
4. GET snapshot ACC-001, date 2025-03-01: exactly one position, AAPL, quantity 100, unit_cost 185.40, price 186.00, market_value 18600.00, cost 18540.00, unrealised_pnl 60.00; totals market_value 18600.00, cost 18540.00, unrealised_pnl 60.00, unpriced_position_count 0.
5. GET snapshot ACC-001, date 2025-03-01, known_at 2025-03-01T12:00:00Z (before the correction): quantity 120, market_value 22320.00, cost 22248.00, unrealised_pnl 72.00.
6. GET /api/v1/trades/TRX-1001: 2 versions (120 then 100) and 3 log entries (Accepted, Duplicate, Correction).

Parse the JSON responses into small typed records or JsonDocument. Compare decimals exactly (they are rounded to 2 places by the API).

## Verify
1. `dotnet test` passes; show the output and how long it took.
2. **Prove the test can fail**: temporarily break the classifier (e.g. treat a Duplicate as a Correction), run the test, show it fails at the right step, then revert and run it green again.
3. Add to README.md: how to run the test (`dotnet test`), and that Docker must be running.

Then: tick build step 9 in docs/PLAN.md, add an entry to AI_USAGE.md (read the last entry number first), suggest a commit message, and stop any process you started. Leave Docker Desktop running.
