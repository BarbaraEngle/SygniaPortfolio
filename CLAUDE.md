# CLAUDE.md

Instructions for Claude Code in this repository.

## Project
Take-home assignment for Sygnia (Senior .NET Developer): a trade ingestion and portfolio snapshot service. Read first:
- `SOLUTION.md`: design, decisions and assumptions
- `docs/API_DESIGN.md`: the API contract
- `docs/SEED_DATA.md`: seed data and expected results
- `docs/PLAN.md`: progress and open items
- `docs/GLOSSARY.md`: trading terms
- The brief (outside the repo; never copy it in): `C:\Users\User\OneDrive\Job Interviews\Sygnia\Sygnia  Senior_Developer_Assignment.pdf`

## Who decides
I make the design decisions. Implement what's documented. If something isn't decided, or you think a decision is wrong, **stop and ask**.

## Stack and rules
- .NET 8 (SDK pinned in `global.json`), ASP.NET Core controllers, EF Core 8 with migrations, SQL Server in Docker, Serilog, Microsoft.FeatureManagement, Swashbuckle.
- Lean Clean Architecture: Domain, Application, Infrastructure, Api, one test project. No MediatR, CQRS or generic repository.
- Tests: xUnit + WebApplicationFactory + Testcontainers. Never EF InMemory. Plain xUnit asserts.
- Data: `decimal`, never `double`. Full precision internally; round money to 2 decimals only in API responses, totals from unrounded values. Times are UTC.
- Config: the dev-only SQL password lives in `docker-compose.yml` and `appsettings.Development.json`; `appsettings.json` has no credentials; no user secrets.
- Visual Studio must open and build the solution (classic `.sln`). Use the dotnet CLI for commands so the README works anywhere. No VS Docker orchestration projects.

## Logging AI usage (required by the assessment)
After each significant step, append an entry to `docs/AI_USAGE_LOG.md` using its template (not to `AI_USAGE.md`, which is my summary): read the last entry number first (the Claude chat writes there too), tool `Claude Code`, my prompt, one or two lines on what you produced.

## Working style
- Small steps; explain large changes before making them.
- Build and run the test before saying something is done.
- Suggest a commit message; don't commit unless asked.
- Stop any process you start (e.g. the API). Leave Docker Desktop running.
