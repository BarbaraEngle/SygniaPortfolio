
# Solution

A .NET 8 service that ingests trades from an upstream system, never applies the same trade twice, applies later corrections, keeps every version and reports a portfolio snapshot for any account, date and point in time.

## In short

- **A trade is never overwritten.** Every version is stored; the newest one counts.
- **Re-sends are recognised** by `external_ref` + `as_of` and a hash of the trade's details, and never applied twice.  The database's unique index guarantees it.
- **Corrections** (a later `as_of`) create a new version.  They can't move a trade to another account or instrument.
- **A feature flag** (`TradeCorrections`) can switch off applying corrections without a deployment; re-send protection is always on.
- **The snapshot** is one stored procedure, used by the API and runnable on its own.  It answers "which day?" (`date`) and, optionally, "using what we knew when?" (`known_at`).
- **Every message is logged** with its outcome and a correlation ID that links the response, the log lines and the audit record.
- **Expected results were worked out by hand** first, and the procedure, API and test all match them.

## Where to look

| Topic | File |
| --- | --- |
| How to run it | [README.md](README.md) |
| API contract | [docs/API_DESIGN.md](docs/API_DESIGN.md) |
| Seed data and hand-worked expected results | [docs/SEED_DATA.md](docs/SEED_DATA.md) |
| Task 2 SQL and how to run it | [usp_GetPortfolioSnapshot.sql](db/StoredProcedures/usp_GetPortfolioSnapshot.sql), [README](db/StoredProcedures/README.md) |
| Domain terms | [docs/GLOSSARY.md](docs/GLOSSARY.md) |
| How I used AI | [AI_USAGE.md](AI_USAGE.md) |

## 1.  Approach

Although I do have extensive experience in banking, it is in the transactional, asset finance and travel domains.  I do not have experience within the trading domain, so I started by trying to gain enough of an understanding to complete the assignment.  ([GLOSSARY](docs/GLOSSARY.md)).  I then went on to design the data model, then Task 2 SQL and finished with Task 1.

## 2.  Architecture

Clean Architecture with four projects and one test project.  No MediatR, CQRS or generic repository: they would add layers without solving a problem here.

| Project | Contains |
| --- | --- |
| **Domain** | Entities; `TradeVersionClassifier`, a pure function that decides each message's outcome; `TradePayloadHash`, a fingerprint (SHA-256) of a trade's details that tells a true re-send from a conflict |
| **Application** | `TradeIngestionService` (the use case) and the small interfaces it needs |
| **Infrastructure** | EF Core 8, migrations, seed data, the per-trade lock, the stored-procedure reader |
| **Api** | Controllers, validation, error responses, correlation ID, logging, feature flag, health check, Swagger |

## 3.  Data model

| Table | Purpose |
| --- | --- |
| `Accounts`, `Instruments`, `Prices` | Reference data, owned elsewhere (seeded here) |
| `TradeVersions` | One row per accepted version.  **Unique (ExternalRef, AsOf)**; rows are never updated |
| `IngestionLog` | One row for **every** message received, with its outcome, reason and raw payload |

- **Precision**: quantities and prices are `decimal(19,6)`, and calculations keep full precision.  Money is rounded to 2 decimals **only in API responses**; totals are rounded once, never added up from rounded lines.
- **Time**: timestamps are UTC `datetime2(7)`; trade and price dates are `date`.

## 4.  Ingestion

Each message is compared with the stored versions of its `external_ref`, in this order:

| Situation | Outcome | HTTP |
| --- | --- | --- |
| New `external_ref` | Accepted | 201 |
| Same `as_of` as a stored version, same details | Duplicate | 200 |
| Same `as_of`, different details | Conflict | 409 |
| Later `as_of`, account or instrument changed | Rejected | 422 |
| Later `as_of` | Correction (held if the flag is off) | 200 |
| Earlier `as_of` than the latest | Ignored (stale) | 200 |
| Invalid, or unknown account/ISIN | Rejected | 400 / 422 |

- **Duplicate or conflict** is decided by a SHA-256 hash of the trade's normalised details, so `120` vs `120.00` or `acc-001` vs `ACC-001` don't matter.  A conflict means the upstream system contradicted itself, so it fails loudly.
- **Duplicates return 200**: senders retry automatically, and a retry should succeed quietly.
- **No moving trades**: a correction that changes the account or instrument is rejected; that should be a cancellation plus a new trade.  This also keeps the snapshot procedure simple.
- **Concurrency**: messages for the same trade take turns (a per-trade lock, `sp_getapplock`); others run in parallel.  I found this race in review: without the lock, simultaneous messages could all be stored, even corrections that the `TradeCorrections` feature flag (§5) had switched off.

Full details: [docs/API_DESIGN.md](docs/API_DESIGN.md).

## 5.  Safe rollout: feature flag

`Microsoft.FeatureManagement`, flag `TradeCorrections` in `appsettings.json`; it can be changed without a restart.

- **It controls only applying corrections**, the new behaviour that changes past positions.
- **Off = corrections held**: logged with their payload (Ignored, "Corrections disabled") and not applied, so they can be replayed later.
- **Re-send protection is never behind the flag.** Applying a trade twice is never acceptable.

## 6.  Portfolio snapshot (Task 1 and Task 2)

The API endpoint calls the stored procedure, so the two can never disagree.

- **`date`** (business time): which day's portfolio.  Trades up to that date, at the latest price on or before it.
- **`known_at`** (system time, optional, default now): use only what was known at that moment, to reproduce a past report exactly as it was sent.  It can't be earlier than `date`.

**How the procedure works**: take the account's trade versions known by `known_at`; keep the newest version of each trade; keep those traded by `date`; then per instrument add up the quantity, work out the unit cost and value it.

- The newest version is chosen **before** filtering by date, because a correction can change the trade date (seed trade TRX-2006 proves it).
- **Unit cost** is the average price of all BUYs; SELLs reduce the quantity, not the unit cost.
- **No price** for an instrument: it's still listed, with no market value, and counted as unpriced in the total.
- **One result set**: a row per instrument plus an account total row.  It validates its own inputs (errors 50001–50004).  Details: [procedure README](db/StoredProcedures/README.md).

## 7.  Performance at higher volumes

**Indexes**

| Index | Purpose |
| --- | --- |
| `(AccountId, ExternalRef, AsOf DESC)` with the trade columns included | Answers the whole snapshot query from one index, already in "newest first" order, so there's no sort and no lookups |
| Unique `(ExternalRef, AsOf)` | Stores each version once; used by ingestion |
| `Prices` primary key `(InstrumentId, PriceDate)` | Already enough to find the latest price |

On 125,008 test trade versions, one account's snapshot went from **378,932** logical reads (the first version, without indexes) to **9**.  The cost is extra storage and slightly slower inserts, worth it for data written once and read many times.

**SARGability**: every filter compares a plain column with a parameter of the same type (no functions on columns, no type conversions), so the indexes can be used.

**As volumes grow**

- **Partitioning and archiving**: `IngestionLog` grows fastest; partition it by month and move old months to an archive.  Old trade versions must stay for audit but can move to cheaper storage.
- **Pre-calculated daily positions**: store each day's positions and calculate from the last one; recalculate from a trade's date when a correction or late trade arrives.
- **Plans and reads**: watch for plans that suit small accounts but not large ones (parameter sniffing); move reporting to a read replica if needed.

## 8.  Logging, errors and testing

- **Logging** (Serilog): readable in Development, JSON otherwise.  Every line carries the correlation ID; Payloads are kept in IngestionLog, not in the logs.
- **Errors** follow the Problem Details standard; `/health` checks the database.
- **Audit endpoint**: `GET /api/v1/trades/{externalRef}` shows every version and every message received.
- **One end-to-end test** (as the brief allows) on a real SQL Server in Docker: submit, re-send, correct, snapshot now, snapshot before the correction, audit trail.  I proved it can fail by breaking the logic on purpose; even then the database refused the duplicate.

## 9.  Security

- **No authentication**, so reviewers can run it with no setup.  In production I'd use OAuth2 client credentials (the administration system is a machine) with scopes such as `trades:write`.  The audit endpoint returns raw payloads, so it would need protecting first.
- **Secrets**: the committed SQL password is for the local Docker container only.  In production: Azure Key Vault or environment variables, ideally a managed identity, and a login with only the rights it needs.

## 10.  Assumptions

| Topic | For this assessment | In production |
| --- | --- | --- |
| Times without a time zone | Treated as UTC | Reject them |
| Moving a trade to another account or instrument | Rejected; the procedure relies on this | Cancellation plus a new trade (not built) |
| SELL bigger than the holding | Accepted with a warning; the position can go negative | Rules belong to the system of record |
| Unit cost | Average of all BUYs; doesn't reset at zero | A method the business chooses |
| SELL-only position | No cost, so no P/L; totals don't reconcile for it | Short-position accounting |
| `known_at` | Compared with the version's `as_of` | Possibly the time we received it |
| Prices | Not versioned | Versioned, for exact reproducibility |
| Currency | USD only; no FX or cash | FX and cash |
| Very large values | Over ~10^15 USD per position would overflow | Wider SQL types |

**Not built**: authentication, batch or queued ingestion, replaying held corrections, gradual flag rollout per account, FX and cash, a UI.

## 11. .NET Framework 4.8 vs modern .NET

| Area | .NET 8 (this solution) | .NET Framework 4.8 |
| --- | --- | --- |
| Hosting | Kestrel, any OS, Docker | IIS, Windows only |
| Data access | EF Core 8 | EF6 (no `DateOnly`, different migrations); Dapper for the procedure |
| Dependency injection | Built in | Add a container (Autofac, Unity) |
| Configuration | `appsettings.json` + environment variables | `web.config` and transforms |
| Logging | Serilog through `ILogger<T>` | Serilog, called directly |
| JSON | System.Text.Json | Newtonsoft.Json |
| Testing | WebApplicationFactory | OWIN TestServer |

**How I'd integrate it**: run it as a separate .NET 8 service next to the existing application, sharing SQL Server, rather than rewriting it to run on .NET Framework 4.8.

**Runtime**: the brief asks for .NET 8, but it reached end of support on 10 November 2026.  I'd move to .NET 10 (supported to November 2028), which for this code is mainly the target framework and package versions.
