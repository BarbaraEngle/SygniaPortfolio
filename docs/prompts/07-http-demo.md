**07 · The .http demo**

| | |
|---|---|
| Used | 2026-12-03, about 16:18 |
| Written in | Claude chat ([AI_USAGE_LOG.md](../AI_USAGE_LOG.md) entry 069) |
| Run by | Claude Code (entry 070) |
| Purpose | Create the request-by-request demo for the video, with expected results and a reset procedure. |
| Result | src/Portfolio.Api/Portfolio.Api.http and a Demo section in the README; every request checked against a reset database. |

---
*Original prompt below, unchanged. References to sections of docs/PLAN.md describe that file as it was when the prompt was used.*

# Prompt: .http demo file

Read CLAUDE.md, docs/API_DESIGN.md and docs/SEED_DATA.md. Create the demo I'll use in the video: `src/Portfolio.Api/Portfolio.Api.http`, so it shows in Visual Studio's Solution Explorer and runs with "Send request".

## Format
- `@baseUrl = http://localhost:5260` at the top, plus a comment block: prerequisites (Docker running, `dotnet ef database update`, API started with the http profile) and **how to reset ACC-001** before re-running the demo.
- Requests separated by `###`, each with a numbered comment that says what it shows and the **expected result** (status, outcome, key numbers), and an `X-Correlation-Id: demo-<n>` header so each request can be found in the logs.
- Only features Visual Studio's .http support handles (variables, comments, headers). No response chaining.

## Requests, in this order (tells the story for the video)
1. GET /health
2. POST TRX-1001, ACC-001, BUY 120 AAPL @ 185.40, trade_date 2025-03-01, as_of 2025-03-01T10:15:00Z: 201 Accepted
3. Same message again: 200 Duplicate (same trade_version_id)
4. Correction: quantity 100, as_of 2025-03-01T14:00:00Z: 200 Correction
5. GET snapshot ACC-001, date 2025-03-01: 100 AAPL, market value 18,600.00, unrealised P/L 60.00
6. Same snapshot with known_at=2025-03-01T12:00:00Z: 120 AAPL, 22,320.00, P/L 72.00 (as reported before the correction)
7. Conflict: as_of 10:15:00Z again with quantity 130: 409
8. Stale: as_of 2025-03-01T09:00:00Z: 200 Ignored ("Stale")
9. Unknown account ACC-999: 422
10. Invalid: quantity 0: 400
11. GET /api/v1/trades/TRX-1001: the audit trail (2 versions, every message logged)
12. Task 2 through the API, ACC-002: snapshot A (date 2025-03-05), B (2025-03-03), C (2025-03-03, known_at 2025-03-03T23:59:59Z), with the expected totals from SEED_DATA.md in the comments
13. A commented-out section (not a request) describing the flag-off demo: set `FeatureManagement:TradeCorrections` to false in appsettings.json while the API runs, send a later as_of for TRX-1001 (expect 200 Ignored, "Corrections disabled", snapshot unchanged), set it back to true.

## Reset
Pick the simplest reliable way to return the database to the seeded state (ACC-001 empty), e.g. `dotnet ef database update 0` followed by `dotnet ef database update`, and put it in the .http header comment and in a short "Demo" section of README.md.

## Verify
Reset the Docker database, start the API, send every request in order (with a script, same bodies and headers as the file), and show me expected vs actual for each. Then reset again so ACC-001 is empty.

Then: tick the .http part of build step 10 in docs/PLAN.md, add an entry to AI_USAGE.md (read the last entry number first), suggest a commit message, and stop any process you started. Leave Docker Desktop running.
