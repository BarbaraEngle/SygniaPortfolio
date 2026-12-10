**05 · Task 1: snapshot and audit endpoints**

| | |
|---|---|
| Used | 2026-12-03, about 15:55 |
| Written in | Claude chat ([AI_USAGE_LOG.md](../AI_USAGE_LOG.md) entry 060) |
| Run by | Claude Code (entries 064, review 065) |
| Purpose | Build the snapshot endpoint on the stored procedure, with rounding only in the response, and the trade audit-trail endpoint. |
| Result | Snapshots A, B, C and the ACC-001 demo matched on every value. Two limits found and documented in SOLUTION.md (huge-value overflow, SELL-only positions). |

---
*Original prompt below, unchanged. References to sections of docs/PLAN.md describe that file as it was when the prompt was used.*

# Prompt: Task 1, snapshot and audit endpoints

Read CLAUDE.md, docs/API_DESIGN.md (sections 2 and 3, D2–D4) and docs/SEED_DATA.md.

## Build
1. **Infrastructure**: `IPortfolioSnapshotReader` implementation that calls `dbo.usp_GetPortfolioSnapshot` with parameters (EF Core 8 `Database.SqlQuery<T>` or ADO.NET), mapping the single result set (INSTRUMENT rows + ACCOUNT row).
2. **Api**: `GET /api/v1/accounts/{accountId}/snapshot?date=yyyy-MM-dd&known_at=...`
   - `date` required (400 if missing or invalid); `known_at` optional (same UTC normalisation as as_of); 404 if the account doesn't exist.
   - Response shape exactly as in API_DESIGN.md. Round market_value, cost, unrealised_pnl, unit_cost and all totals to 2 decimals with MidpointRounding.AwayFromZero; quantity and price as stored. Totals come from the ACCOUNT row, never summed from rounded lines. Unpriced positions have null price/market value/P&L.
3. **Api**: `GET /api/v1/trades/{externalRef}`: all versions (oldest first) and all IngestionLog entries for the reference; 404 if never seen.

## Verify
Show me expected vs actual (from docs/SEED_DATA.md) for:
- ACC-002 snapshots A, B and C (every rounded value)
- ACC-001 (empty: no positions, totals 0)
- Unknown account (404), missing date (400)
- GET /api/v1/trades/TRX-2002 (two versions) and TRX-9999 (404)

Then: add an entry to AI_USAGE.md (read the last entry number first), suggest a commit message, and stop any process you started.
