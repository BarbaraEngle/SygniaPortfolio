# Plan

Sygnia Senior Developer take-home assignment (via OfferZen), started 2 December 2026.
Design decisions, assumptions and trade-offs are in [SOLUTION.md](../SOLUTION.md); this file tracks the approach and progress.

## Approach
1. **Learn the domain first** ([GLOSSARY.md](GLOSSARY.md)); I hadn't worked in trading before.
2. **Data model before code**, reviewed on paper.
3. **Task 2 SQL before the API**: the SQL proves the data model handles corrections and as-of cutoffs.
4. **Expected results by hand** ([SEED_DATA.md](SEED_DATA.md)) before writing the SQL, then reused for the API and the test.
5. **API design agreed on paper** ([API_DESIGN.md](API_DESIGN.md)) before implementing it.
6. AI tools: Claude chat for planning and review, Claude Code for implementation, with prompts kept in [prompts/](prompts/) and a summary in [AI_USAGE.md](../AI_USAGE.md) and every step in [AI_USAGE_LOG.md](AI_USAGE_LOG.md).

## Technologies
| Area | Choice |
|---|---|
| Runtime | .NET 8 (as the brief requires; SDK 8.0.422 pinned in `global.json`) |
| API | ASP.NET Core Web API, controllers, Swagger |
| Data | SQL Server 2022 in Docker, EF Core 8, migrations (schema, seed data, stored procedure) |
| Logging | Serilog (structured, correlation ID) |
| Feature flag | Microsoft.FeatureManagement (`TradeCorrections`) |
| Tests | xUnit, WebApplicationFactory, Testcontainers (real SQL Server) |
| Demo | `.http` file (Visual Studio) |
| Tools | Visual Studio, Git, Claude chat, Claude Code |

## Build steps
1. [x] Data model designed and reviewed
2. [x] Solution skeleton (5 projects, `global.json`, Git)
3. [x] EF Core entities and first migration
4. [x] Seed data
5. [x] Expected results worked out by hand
6. [x] Task 2: stored procedure and indexes, checked against the expected results
7. [x] Task 1: ingestion (re-sends, corrections, conflicts, feature flag, logging, health), plus the per-trade lock
8. [x] Task 1: snapshot and audit endpoints
9. [x] End-to-end test
10. [ ] Demo and write-up
    - [x] `.http` demo
    - [x] README.md
    - [ ] SOLUTION.md: edit the draft into my own words
    - [ ] AI_USAGE.md: check the summary and the reasons in my own words
    - [ ] Video

## Open items
- [x] **Authentication**: not implemented, so reviewers can run the service with no setup; the production approach is documented in SOLUTION.md §10 (decided 2026-12-03).
- [x] Final check: a clean clone runs from the README alone (checked 2026-12-04 on commit c5a156e).

## Deliverables
- [ ] GitHub repository, public or shared with submissions@offerzen.com
- [x] README.md (how to run locally)
- [ ] SOLUTION.md (design and trade-offs)
- [ ] AI_USAGE.md (prompts and reasoning)
- [ ] Video, 5–10 minutes (Loom)
