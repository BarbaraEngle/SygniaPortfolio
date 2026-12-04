
# Solution

A .NET 8 service that ingests trades from an upstream system, never applies the same trade twice, applies later corrections, keeps every version and reports a portfolio snapshot for any account, date and point in time.

## Where to look

| | |
| --- | --- |
| How to run it | [README.md](README.md) |
| API contract | [docs/API_DESIGN.md](docs/API_DESIGN.md) |
| Seed data and hand-worked expected results | [docs/SEED_DATA.md](docs/SEED_DATA.md) |
| Task 2 SQL | [db/StoredProcedures/usp_GetPortfolioSnapshot.sql](db/StoredProcedures/usp_GetPortfolioSnapshot.sql) (how to run it: [README](db/StoredProcedures/README.md)) |
| Domain terms | [docs/GLOSSARY.md](docs/GLOSSARY.md) |
| How I used AI | [AI_USAGE.md](AI_USAGE.md) |

---

## 1. Approach

Although I do have extensive experience in banking, it is in the transactional, asset finance and travel domains.  I do not have experience within the trading domain, so I started with the domain ([GLOSSARY](docs/GLOSSARY.md))  I then went on todesign the **data model first**: correctness for re-sends, corrections and as-of reporting lives in the data, and the Task 2 SQL proves the model before an API is built on it. Expected results were **worked out by hand** before any SQL was written, then used to check the procedure, the API and the test.

## 2. Architecture

Clean Architecture: four projects plus one test project. No MediatR, CQRS or generic repository; they would add layers without solving a problem here.

| Project | Responsibility |
| --- | --- |
| **Domain** | Entities, `TradePayloadHash`, and `TradeVersionClassifier`: a pure function deciding Accepted / Correction / Duplicate / Conflict / Ignored / Rejected. No I/O. |
| **Application** | `TradeIngestionService` (the use case) and the narrow interfaces it needs (`ITradeStore`, `IReferenceDataReader`, `IPortfolioSnapshotReader`). No EF dependency. |
| **Infrastructure** | EF Core 8, migrations, seed data, the stored-procedure reader, the per-trade lock. |
| **Api** | Controllers, request parsing and validation, ProblemDetails, correlation ID, Serilog, feature flag, health checks, Swagger. |

## 3. Data model

**Principle: a trade is never overwritten.** Every accepted version is a new row; the current trade is the version with the latest `AsOf`.

| Table | Purpose | Key points |
| --- | --- | --- |
| `Accounts`, `Instruments`, `Prices` | Reference data (owned elsewhere; seeded here) | `Isin` unique; `Prices` PK (InstrumentId, PriceDate) |
| `TradeVersions` | Business data: one row per accepted version | **Unique (ExternalRef, AsOf)**; `PayloadHash` (SHA-256); immutable (`init`-only) |
| `IngestionLog` | Operational audit: one row for **every** message, including invalid ones | Outcome, reason, raw payload, correlation ID |

- **Precision**: quantities and prices `decimal(19,6)`; calculations kept at full precision (unit cost to 12 places in SQL). Money is rounded to 2 decimals (MidpointRounding.AwayFromZero) **only in API responses**, and totals are rounded once, never summed from rounded lines. `decimal`, never `double`.
- **Time**: `AsOf`/`ReceivedAtUtc` are UTC `datetime2(7)`; `TradeDate`/`PriceDate` are `date` (`DateOnly`).
- **Database safeguards**: CHECK constraints (quantity > 0, price > 0, allowed Side/Outcome values) and `Restrict` foreign keys. Side and Outcome are stored as readable text.

## 4. Ingestion: re-sends, corrections and conflicts

Each message is compared with the stored versions of its `external_ref`, **in this order**:

| Situation | Outcome | HTTP |
| --- | --- | --- |
| No version yet | Accepted | 201 |
| A version with the same `as_of` exists, same hash | Duplicate | 200 |
| A version with the same `as_of` exists, different hash | Conflict | 409 |
| Later `as_of` than the latest version, account or instrument changed | Rejected (flag on or off) | 422 |
| Later `as_of` than the latest version | Correction (flag off: held, see 5) | 200 |
| Earlier `as_of` than the latest version | Ignored (stale) | 200 |
| Invalid / unknown account or ISIN | Rejected | 400 / 422 |

- The exact-`as_of` check comes first, so a re-send of v1 after v2 exists is a Duplicate, not Stale.
- **Duplicate vs conflict** is decided by a SHA-256 hash of the *normalised* business fields (stored account ID and ISIN, side, quantity, price, trade date), so `120` vs `120.00` or `acc-001` vs `ACC-001` are still duplicates. A conflict means the upstream system contradicted itself; failing loudly (409) is safer than guessing.
- **Duplicates return 200**, not an error: senders retry automatically, and a retry should succeed quietly (idempotency).
- **Unknown account or ISIN: 422.** Reference data is owned elsewhere; this service doesn't create it.
- **A correction cannot change the account or instrument: 422.** Moving a trade changes two positions, possibly in two clients' accounts, so it should be explicit: a cancellation plus a new trade, agreed with the administration system. It also keeps every version of a trade on one account, which simplifies the snapshot procedure (§6). Stored values are compared, so `acc-001` is the same account.
- **Concurrency**: read, classify and write run in one transaction holding an exclusive `sp_getapplock` per `external_ref`. Messages for different trades run in parallel; messages for the same trade take turns (5-second wait, then 503 so the sender retries). The unique (ExternalRef, AsOf) index is the final guard. I found this race in review: before the lock, ten simultaneous messages with different `as_of` values could all be stored, even with the flag off.

## 5. Safe rollout: feature flag

`Microsoft.FeatureManagement`, flag **`TradeCorrections`** in `appsettings.json` (reloads without a restart).

- **What it controls**: only *applying corrections*, the new behaviour that changes past positions and downstream totals.
- **Off = corrections held**: the message is logged with its payload (Ignored, "Corrections disabled", 200) and nothing changes. Held corrections can be replayed later from IngestionLog.
- **Never behind the flag**: duplicate protection. Applying a trade twice is never acceptable, and the unique index enforces it regardless.
- The flag state is logged at startup; a held correction logs what it would have changed.
- **Next step (not built)**: per-account targeting (enable for one account first), and a replay endpoint.

## 6. Portfolio snapshot (Task 1 + Task 2)

`GET /api/v1/accounts/{id}/snapshot?date=…&known_at=…` calls the Task 2 stored procedure, so the API and the SQL can never disagree.

### Two time parameters

- `@AsOfDate` (business date): trades with `TradeDate` on or before it, and the latest price on or before it.
- `@KnownAt` (system time, default now): only versions with `AsOf` on or before it. This reproduces a past report exactly as it was, before later corrections or late trades ([SEED_DATA](docs/SEED_DATA.md) results B vs C).
- `known_at` may not be earlier than the start of `date` (00:00 UTC): the API answers 400.

### Procedure rules

- **It validates its inputs**, because it can be run on its own: a missing account or date, an unknown account, or a `@KnownAt` earlier than the date raises error 50001–50004 ([details](db/StoredProcedures/README.md#errors)). The API checks these first.
- **The latest version is chosen before filtering by trade date.** A correction can change it; filtering first would bring back a superseded version. Seed trade TRX-2006 (trade date corrected to after every snapshot date) proves it.
- **Only the account's own versions are read.** A trade never moves to another account or instrument, because ingestion rejects such a correction (§4). Data written another way (e.g. a manual fix) that moved a trade would give wrong results.
- **Unit cost**: weighted average of all BUYs up to the date (total BUY cost / total BUY quantity); SELLs reduce quantity, not unit cost.
- **Missing price**: the instrument is still listed with null market value and P/L; totals cover priced instruments and `unpriced_position_count` says how many are missing.
- **One result set**: INSTRUMENT rows plus an ACCOUNT total row (GROUPING SETS). An account with no positions still gets a total row of 0.
- Set-based: CTEs, `ROW_NUMBER()`, `OUTER APPLY TOP (1)` for the price. Full precision; the API rounds.

## 7. Performance and maintainability at higher volumes

**Indexes for the procedure** (defined in the EF model, created by migration):

| Index | Serves |
| --- | --- |
| `(AccountId, ExternalRef, AsOf DESC)` INCLUDE (InstrumentId, Side, Quantity, Price, TradeDate) | The covering index: seek on the account, versions already latest first within each trade, so ranking needs no sort and no key lookups. Also serves the foreign key to Accounts. |
| Unique `(ExternalRef, AsOf)` | Not read by the procedure: it stores each version only once and serves ingestion's lookup. |
| `Prices` PK `(InstrumentId, PriceDate)` | Already enough for "latest price on or before". |

Measured on 125,008 synthetic versions (200 accounts), one account's snapshot: the first version of the procedure, which also followed trades across accounts, took 378,932 TradeVersions logical reads before its indexes and 1,510 with them. The simplified procedure with the indexes above takes **9**. The cost of the indexes is extra storage and slightly slower inserts, the right trade for data written once and read many times. Both are rebuilt with `DROP_EXISTING = ON`, so uniqueness is never absent.

**SARGability**: every predicate compares a bare column with a parameter of the same type (`AccountId = @AccountId`, `AsOf <= @KnownAt`, `PriceDate <= @AsOfDate`); no functions on columns, no implicit conversions.

### As volumes grow

- **Parameter sniffing**: account sizes vary widely; monitor plans and consider `OPTION (RECOMPILE)` or plan guides for very large accounts.
- **Materialised end-of-day positions**: store daily position snapshots and compute from the last one plus newer trades. A correction or late trade invalidates snapshots from its trade date onwards, which are then rebuilt.
- **Partitioning and archival**: `IngestionLog` grows fastest; partition it by month on `ReceivedAtUtc` and switch old partitions to an archive table under a retention policy. Superseded trade versions must stay for audit, but older years could move to cheaper storage (e.g. a columnstore archive). Partitioning `TradeVersions` by trade date helps archival but not snapshots, which need all history up to the date.
- **Reads**: reporting can move to a read replica.
- **Maintainability**: the procedure lives as a readable `.sql` file with its rules in a header comment, deployed by migration; the hand-worked seed results act as a regression check.

## 8. Operability

- **Serilog**: readable console in Development, compact JSON otherwise. Every line has a correlation ID (`X-Correlation-Id` in and out, also stored in IngestionLog), so an API response, its log lines and its audit row can be linked. Warnings for conflicts, rejections, held corrections, oversells and symbol mismatches. Payloads are not logged; they're in IngestionLog.
- **Log levels**: Information for normal outcomes (Accepted, Correction, Duplicate, Ignored); Warning for anything someone may need to look at; Error for unexpected failures. The request summary line logs a 503 as Warning, because it's expected and retryable.
- **ProblemDetails** for all errors. **`/health`** includes a database check (503 when the database is down).
- **Audit endpoint** `GET /api/v1/trades/{externalRef}`: every version and every message received.

## 9. Testing

- **One end-to-end test**, as the brief allows: a real SQL Server in Testcontainers, the real migrations, the API in memory. It submits, re-sends and corrects a trade, then checks the snapshot now, the snapshot known before the correction, and the audit trail.
- **Proven to fail**: with the classifier deliberately broken, it failed at the right step. Even then the unique index refused to store the duplicate: defence in depth.
- Plain xUnit asserts (FluentAssertions v8 needs a commercial licence). xUnit 2.9.3 is now marked legacy in favour of xUnit v3; an easy upgrade.
- **With more time**: unit tests for `TradeVersionClassifier` and the hash normalisation, and SQL tests for the procedure (tSQLt).

## 10. Security

- **Authentication is not implemented**, so reviewers can run the service with no setup. In production the administration system is a machine client, so I'd use **OAuth2 client credentials** via the company identity provider (e.g. Entra ID) with scopes such as `trades:write` and `portfolio:read`. Note: the audit endpoint returns raw payloads, so it needs authorisation before going anywhere real.
- **Secrets**: the committed SQL password is a throwaway value for the local Docker container only; `appsettings.json` has no credentials. In production: environment variables or Azure Key Vault, ideally a managed identity (no password), and a least-privilege login rather than `sa`.
- **Input**: strict validation (sizes, decimal precision, enums), parameterised SQL throughout, raw payloads never logged.

## 11. Assumptions and simplifications

| Topic | Assumption | In production |
| --- | --- | --- |
| Times without a zone | Treated as UTC (the brief says times are UTC); offsets are converted | Reject with 400: guessing time zones causes off-by-hours errors |
| Corrections changing account or instrument | Rejected (422): a trade never moves to another account or instrument. The snapshot procedure relies on this and reads only the account's own versions, so data written another way (e.g. a manual fix) that moved a trade would give wrong results | A cancellation plus a new trade, agreed with the administration system (cancellations aren't built) |
| Oversells (SELL > holding) | Accepted with a warning; the position can go negative | Trading rules belong to the system of record |
| Unit cost | Simple weighted average of BUYs; doesn't reset when a position goes to zero | A running average or lot-based method, as the business requires |
| SELL-only positions | No cost basis: cost and P/L null, counted in market value only, so totals don't reconcile for such an account | Proper short-position accounting |
| Known-at cutoff | Compared with `AsOf` (upstream issue time), as the brief describes | Possibly `ReceivedAtUtc` for a strict "what did we know" view |
| Prices | Not versioned; `@KnownAt` applies to trades only | Versioned prices if reports must be reproducible exactly |
| Currency | Everything in USD; no FX or cash | FX conversion and cash movements |
| Seed trades | Loaded by migration, so they have no IngestionLog rows | Everything arrives through ingestion |
| Value range | Calculated values are `decimal(28,12)`: a single position over ~10^15 USD would overflow | Widen to `decimal(38,12)` |

**Deliberately not built**: authentication, batch submission, queue-based (asynchronous) ingestion, replaying held corrections, per-account flag targeting, FX and cash, a UI.

## 12. .NET Framework 4.8 vs modern .NET

If this had to live in an existing .NET Framework 4.8 estate:

| Area | .NET 8 (this solution) | .NET Framework 4.8 |
| --- | --- | --- |
| Hosting | Kestrel, cross-platform, Docker | IIS / System.Web, Windows only |
| Web framework | ASP.NET Core controllers | ASP.NET Web API 2 / MVC 5 |
| Data access | EF Core 8: `DateOnly`, `HasData`, `SqlQuery<T>`, include columns on indexes | EF6: no `DateOnly`, different migrations and seeding; Dapper is a common choice for the stored procedure |
| Dependency injection | Built in | A container such as Autofac or Unity |
| Configuration | `appsettings.json` + environment variables, `IOptions<T>`, reload on change | `web.config` + transforms; configuration builders for secrets |
| Logging | Serilog through `ILogger<T>` | Serilog works too, but called directly (no built-in `ILogger` pipeline) |
| Feature flags | Microsoft.FeatureManagement | Also works (it targets .NET Standard 2.0), with Microsoft.Extensions.Configuration added |
| JSON | System.Text.Json, snake_case built in | Newtonsoft.Json |
| Testing | WebApplicationFactory + Testcontainers | OWIN TestServer; Testcontainers still works |
| Packages | SDK-style projects, PackageReference | Often packages.config; convert to PackageReference first |

**How I'd integrate it**: run this as a **separate .NET 8 service** next to the existing application (strangler pattern), sharing SQL Server, rather than back-porting it. Shared rules could move into a .NET Standard 2.0 library, although the Domain project would need small changes first (`DateOnly` and `required` members aren't available there).

**Runtime note**: the brief asks for .NET 8, so I used it, but .NET 8 reached end of support on 10 November 2026. I'd move to .NET 10 (LTS to November 2028); for this code that is mostly the target framework and package versions.
