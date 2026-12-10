# Trade Ingestion and Portfolio Snapshot Service

A .NET 8 Web API that ingests trades from an upstream administration system without applying re-sends twice, applies later corrections while keeping an audit trail, and reports a portfolio snapshot (positions, valuation, unrealised P/L in USD) for any account, date and point in time.

| Document | Contents |
|---|---|
| [SOLUTION.md](SOLUTION.md) | Design, trade-offs, assumptions, performance, .NET Framework 4.8 comparison |
| [docs/API_DESIGN.md](docs/API_DESIGN.md) | The API contract |
| [docs/SEED_DATA.md](docs/SEED_DATA.md) | Seed data and hand-worked expected results |
| [db/StoredProcedures/README.md](db/StoredProcedures/README.md) | Running the Task 2 stored procedure on its own |
| [docs/GLOSSARY.md](docs/GLOSSARY.md) | Trading terms |
| [AI_USAGE.md](docs/AI_USAGE.md) | How AI tools were used: prompts and reasoning |

## Prerequisites
- .NET 8 SDK 8.0.422 or later in the 8.0 line (see `global.json`)
- Docker with Linux containers
- Ports **1433** (SQL Server) and **5260** (the API) free. If something else uses 1433, such as a locally installed SQL Server, stop it first. `dotnet test` needs neither port.

## Run locally
From the repository root:

1. Start SQL Server and wait until it's healthy:
   ```
   docker compose up -d --wait
   ```
2. Restore the local tools (`dotnet-ef`):
   ```
   dotnet tool restore
   ```
3. Create the database (schema, seed data and stored procedure):
   ```
   dotnet ef database update --project src/Portfolio.Infrastructure --startup-project src/Portfolio.Api
   ```
4. Start the API:
   ```
   dotnet run --project src/Portfolio.Api --launch-profile http
   ```
5. Open Swagger at <http://localhost:5260/swagger>.

Ctrl+C stops the API. `docker compose down` stops SQL Server and keeps the data; add `-v` to delete it.

**Configuration**: nothing to set up. The SQL Server password in `docker-compose.yml` and `appsettings.Development.json` is a throwaway value for this local container only; `appsettings.json` has no credentials. To use another SQL Server, set the `ConnectionStrings__Portfolio` environment variable.

## Demo
[src/Portfolio.Api/Portfolio.Api.http](src/Portfolio.Api/Portfolio.Api.http) walks through the service request by request, with the expected result above each one. With the API running, open it in Visual Studio and use "Send request" from the top down.

To run it again, reset the database to its seeded state (ACC-001 empty). Stop the API first, then:
```
dotnet ef database drop --force --project src/Portfolio.Infrastructure --startup-project src/Portfolio.Api
dotnet ef database update --project src/Portfolio.Infrastructure --startup-project src/Portfolio.Api
```

## Dates and times
| Field | Format | Notes |
|---|---|---|
| `trade_date`, `date` | Date only: `2025-03-01` | Exactly `yyyy-MM-dd`; a time (`2025-03-01T10:15:00`) is rejected (400) |
| `as_of`, `known_at` | Timestamp with a `T`: `2025-03-01T10:15:00Z` | Stored in UTC. `Z` is UTC, an offset such as `+02:00` is converted (send `+` as `%2B` in a URL), no zone is treated as UTC. A date on its own (`2025-03-01`) is rejected, so midnight is never chosen by accident |

`known_at` is optional: leave it out for "everything known now". To see a day as it was reported at the end of that day, use e.g. `known_at=2025-03-03T23:59:59Z`. It can't be earlier than `date`. More detail: [docs/API_DESIGN.md](docs/API_DESIGN.md).

## Run the test
Docker must be running. From the repository root:
```
dotnet test
```
One end-to-end test submits a trade, re-sends it, corrects it, and checks the snapshot and the audit trail. It starts its own throwaway SQL Server container and applies the migrations, so the steps above aren't needed and your local database isn't touched. The first run is slower while Docker downloads the SQL Server image.
