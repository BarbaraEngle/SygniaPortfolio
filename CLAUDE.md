# CLAUDE.md

Instructions for Claude Code working in this repository.

## Project
Take-home assignment for Sygnia (Senior .NET Developer): a Trade Ingestion and Portfolio Snapshot Service.
The service ingests trades from an upstream administration system and must not apply re-sent trades twice. Later corrections must update results while keeping an audit trail. It also produces a daily portfolio snapshot in USD.

Read these before starting any task:
- `docs/PLAN.md`: the plan, decisions, open questions and build order
- `docs/GLOSSARY.md`: domain terms (trade, ISIN, as_of, position, average cost, unrealised P/L)
- The assignment brief (kept outside the repo, do not copy it in): `C:\Users\User\OneDrive\Job Interviews\Sygnia\Sygnia  Senior_Developer_Assignment.pdf`

## Who decides
I am the developer and I make the design decisions. Implement what has been decided in `docs/PLAN.md`.
If something is not decided yet, or you think a decision is wrong, **stop and ask me**. Don't choose for me.
In particular, do not create entities, tables or migrations until the data model has been agreed and written down in `docs/PLAN.md`.

## Decided
- **.NET 8**, C#, ASP.NET Core Web API. SDK pinned with `global.json` (8.0.422, rollForward latestFeature).
- **SQL Server in Docker** (docker-compose.yml) with SQL authentication. The dev-only SA password (must meet SQL Server complexity rules, e.g. `Dev_Passw0rd!`) goes in `docker-compose.yml` and `appsettings.Development.json` so reviewers can run with no setup. `appsettings.json` must contain no credentials. Environment variables can override. No user secrets. Never commit any real credential.
- **Entity Framework Core 8** with **EF Core migrations** for schema and seed data.
- **Serilog**, structured logging.
- **Swagger / OpenAPI** (Swashbuckle).
- **xUnit** + WebApplicationFactory + **Testcontainers for SQL Server**. One end-to-end test. Never EF InMemory.
- **.http file** for the demo.
- **Clean Architecture, kept lean**: Domain, Application, Infrastructure, Api, plus one test project. No MediatR, CQRS or generic repository unless I ask for them.

## Tooling
- I work in **Visual Studio** (the solution must open and build there), with Claude Code in a separate terminal.
- Use the **dotnet CLI** for commands (`dotnet new`, `dotnet ef`, `dotnet test`), so README instructions work on any OS without Visual Studio.
- The solution file is a classic `.sln` created with the pinned .NET 8 SDK.
- Don't add Visual Studio Docker/Compose orchestration projects; `docker-compose.yml` runs SQL Server only.

## Data rules
- Times are ISO 8601 UTC.
- Store and calculate at full precision. Round money to 2 decimals **only** in API responses. Totals are calculated from unrounded values, then rounded.
- Use `decimal`, never `double`, for money, prices, quantities and FX rates.

## Logging AI usage (required by the assessment)
After each significant step (new project, feature, migration, fix, test), append an entry to `AI_USAGE.md` using the entry template in that file:
- Number it after the last entry and include the date and time.
- Tool: `Claude Code`.
- Prompt: my prompt, verbatim or close to it.
- What it produced: one or two lines.
- Leave **"What I did with it"** and **"Why"** blank. I fill those in myself.

## Working style
- Small steps. Explain what you're about to change before large changes.
- Build and run the tests before saying something is done.
- Suggest a commit message after each step; don't commit unless I ask.
- When you start the API to test it, always stop it again when you're done.
