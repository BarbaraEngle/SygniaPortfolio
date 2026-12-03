# Plan: Trade Ingestion and Portfolio Snapshot Service

Sygnia Senior Developer take-home assignment (via OfferZen).
Started: 2026-12-02

---

## 1. Understand the domain

I haven't worked in trading before, so I need to understand the business concepts before designing anything.

- [ ] **What does a trade include?**
  Find out what a trade is and what each field means
  (external_ref, account_id, instrument/ISIN, side, quantity, price, trade_date, as_of).
- [ ] **What is a daily portfolio snapshot?**
  Find out what a daily portfolio snapshot means: positions, valuation, and how it's used for operational reporting.

See also: [GLOSSARY.md](GLOSSARY.md) for definitions of the domain terms.

### Notes
**A trade** is one instruction to buy or sell a quantity of an investment (e.g. shares) at a price. It's mainly about shares, not currencies.

| Field | Example | Meaning |
|---|---|---|
| external_ref | TRX-1001 | Upstream admin system's ID for the trade. Used to detect re-sends and corrections. |
| account_id | ACC-001 | The investor account it belongs to. |
| instrument | ISIN US0378331005 / AAPL | What was traded. ISIN = 12-char international security ID; symbol = ticker. |
| side | BUY / SELL | BUY adds to holdings, SELL reduces them. |
| quantity | 120 | Number of shares. |
| price | 185.40 | Price per share. 120 x 185.40 = $22,248.00 cost. |
| trade_date | 2025-03-01 | When the trade happened. |
| as_of | 2025-03-01T10:15:00Z | When the admin system issued this *version* of the record (a version timestamp). |

- Same external_ref + same/earlier as_of = **re-send** -> ignore.
- Same external_ref + later as_of with changed values = **correction** -> new version replaces old; keep old for audit.

**A daily portfolio snapshot** is a picture of an account on a given date:
1. **Positions**: per instrument, total bought minus total sold, from trades up to that date.
2. **Market value**: quantity x that day's price; summed for the account total (in USD).

Worked example (brief's data): BUY 120 AAPL @ 185.40, price on 2025-03-01 = 186.00
- Market value = 120 x 186.00 = $22,320.00
- Cost = 120 x 185.40 = $22,248.00
- Unrealised P/L = +$72.00 (profit if sold now; not sold yet). Needed for Task 2.
- After a correction to quantity 100: market value = $18,600.00. A re-send changes nothing.

**Cost basis** = what was paid for the shares currently held. It's needed for unit cost and unrealised P/L (Task 2). The brief lets me simplify it to **average cost per instrument per account**.

Example: BUY 100 @ $10, BUY 100 @ $20, then SELL 50 @ $25.

| Method | Unit cost of remaining 150 | Realised P/L on the sale |
|---|---|---|
| Average cost (brief's suggestion) | (1,000 + 2,000) / 200 = $15.00 | 50 x (25 - 15) = $500 |
| FIFO (oldest shares sold first) | (50x10 + 100x20) / 150 = $16.67 | 50 x (25 - 10) = $750 |

- Average cost: BUYs change the average; SELLs reduce quantity but **not** the average unit cost.
- "Per instrument per account" = one average for each account + instrument pair.
- Simplification: no tracking of individual purchase lots.
- [x] Decided: a SELL that exceeds the quantity held is **accepted**, and a warning is logged. Enforcing trading rules is not this service's job; the administration system is the system of record. The snapshot shows the negative position.
- [x] Follows from the unit-cost decision (simple weighted average of all BUYs): the average does **not** reset when a position goes to zero and is bought again. Accepted simplification; a running average would reset. Note in SOLUTION.md.
- Because corrections can change earlier trades, calculating cost from the trade history each time is safer than storing a running average that would need fixing.

**Currency/FX** is optional: snapshot is always USD; FX only needed if something is priced in another currency (USD-ZAR 18.72 means $1 = R18.72).


---

## 2. Open questions

- [x] .NET version: **.NET 8**, as the brief specifies. Asked the recruiter (Shanique) on 2026-12-02 whether .NET 10 is acceptable; no reply by 2026-12-03 morning, so proceeding with .NET 8. Note in SOLUTION.md that .NET 8 reached end of support on 10 Nov 2026 and how to move to .NET 10.
- [x] Feature flag: **Microsoft.FeatureManagement**, flag `TradeCorrections` (config `"FeatureManagement": { "TradeCorrections": true }`, reloads without restart).
  - **On**: full behaviour per the outcome table.
  - **Off ("corrections held")**: new trades, duplicates, stale and conflicts behave as normal. A later-as_of message is **not applied**: it's logged in IngestionLog with its payload, Outcome = `Ignored`, RejectionReason "Corrections disabled", 200 OK. Held corrections can be replayed later from the stored payload.
  - **Never flagged**: duplicate protection (unique index + hash check) is a safety guarantee and always on.
  - **Logging**: flag state logged at startup; when a correction is held, the log records what would have been applied (old vs new values).
  - **Not built (SOLUTION.md)**: per-account targeting / percentage rollout via a FeatureManagement targeting filter, and a replay endpoint for held corrections.

---

### Security
- [ ] Authentication: no full IdP (not required, and reviewers must be able to run it without one). Decide between no auth (documented) and a simple API key. Document the production approach in SOLUTION.md: OAuth2 client credentials (machine-to-machine) via an IdP such as Entra ID, with scope-based authorisation.
- [x] Database auth: SQL auth against SQL Server in Docker. The dev-only SA password (meets SQL Server complexity rules) is committed in `docker-compose.yml` and `appsettings.Development.json` so reviewers can run it with no setup; it's a throwaway local value, not a real secret. `appsettings.json` has no credentials. Environment variables (e.g. `ConnectionStrings__Portfolio`) can override it. No user secrets needed. Tests use Testcontainers (own password). SOLUTION.md: production uses environment variables / Azure Key Vault, ideally a managed identity, and a least-privilege login (not `sa`).
- [ ] Baseline: input validation, HTTPS, parameterised SQL (EF does this), no secrets or sensitive data in logs.

### Rules from the brief
- Time values are ISO 8601 UTC (e.g. `2025-03-01T10:15:00Z`).
- Monetary amounts are rounded to 2 decimals **in responses**.
- Internally, use whatever precision I consider appropriate, and document it in SOLUTION.md.

- **Decided:** store values at full precision in the database, do calculations at full precision, and round to 2 decimals only when building the API response.
- [ ] Precision: still to decide the actual sizes (C# types, SQL `decimal(p,s)` per value type), the rounding rule, and whether the Task 2 SQL rounds its output.
- [x] Time: UTC `DateTime` -> `datetime2(7)`; dates `DateOnly` -> `date` (see section 4).

## 3. Technologies

Status: **Required** = named in the brief; **Decided** = my choice, confirmed; **To research** = not yet decided; **Optional** = only if time allows.

| Area | Technology | Status | Purpose / notes |
|---|---|---|---|
| Language | C# | Required | |
| Runtime | .NET 8 | Required | Decided (no reply on .NET 10). Install the .NET 8 SDK and pin it with global.json. Out of support since 10 Nov 2026; noted in SOLUTION.md. |
| Web framework | ASP.NET Core Web API | Required | HTTP endpoints for trades and snapshots. |
| Database | SQL Server | Required | The brief says SQL Server only. |
| Local database hosting | SQL Server in Docker (docker-compose.yml) | Decided | Cross-platform, SQL auth, one command for reviewers. Connection string configurable, so LocalDB works as a Windows fallback. |
| Data access | Entity Framework Core 8 | Required | Persistence. |
| Schema setup | EF Core migrations | Decided | Creates the database and seed data. Applied with `dotnet ef database update` as a README step; the API does not migrate at startup (decided 2026-12-03). The brief allows migrations and/or SQL scripts. |
| Task 2 SQL | T-SQL stored procedure or view, plus index DDL | Required | Snapshot with unit cost and unrealised P/L. Deployed via a migration or a script. |
| Source control | Git + GitHub | Required | Repo public or shared with submissions@offerzen.com. |
| Logging | Microsoft.Extensions.Logging + Serilog (structured JSON) | Decided | Structured, operationally useful logs. |
| Feature flag | Microsoft.FeatureManagement | Decided | Flag `TradeCorrections` controls applying corrections only. Duplicate protection is always on. |
| API docs | Swagger / OpenAPI (Swashbuckle) | Decided | Lets reviewers try the API in a browser. |
| Testing | xUnit + WebApplicationFactory | Decided | One end-to-end test (submit, re-send, correct, snapshot). |
| Test database | Testcontainers for SQL Server | Decided | Real SQL Server in a throwaway container per test run. Not EF InMemory, which doesn't enforce unique indexes. |
| Demo | .http file | Decided | Initial trade, duplicate, correction, snapshot. Runs in Visual Studio, Rider or VS Code (REST Client). |
| UI | Blazor (or Kendo UI) | Optional | Snapshot and recent events page. |
| IDE | Visual Studio, with Claude Code in a separate terminal | Decided | Keep VS updated so it supports SDK 8.0.4xx. README uses dotnet CLI so it doesn't depend on VS. |
| AI tools | Claude (chat) for planning/review; Claude Code for implementation | In use | Logged in AI_USAGE.md. |
| Video | Loom | Required | 5–10 minute walkthrough. |

## 4. Design

### Data model (agreed 2026-12-03)

Principle: never overwrite a trade. Each accepted version is a new row; the current trade is the version with the latest AsOf.

**Accounts**
| Column | Type | Notes |
|---|---|---|
| AccountId | nvarchar(20), PK | e.g. ACC-001 (natural key from the feed) |
| Name | nvarchar(100) | |
| BaseCurrency | char(3) | USD |

**Instruments**
| Column | Type | Notes |
|---|---|---|
| InstrumentId | int, PK | Surrogate key |
| Isin | char(12), unique | Natural key from the feed |
| Symbol | nvarchar(20) | |
| Currency | char(3) | |

**Prices**
| Column | Type | Notes |
|---|---|---|
| InstrumentId | FK | PK (InstrumentId, PriceDate) |
| PriceDate | date | |
| Price | decimal(19,6) | |

**TradeVersions**: one row per accepted version (business data)
| Column | Type | Notes |
|---|---|---|
| TradeVersionId | bigint, PK | |
| ExternalRef | nvarchar(50) | Unique index (ExternalRef, AsOf) |
| AsOf | datetime2 (UTC) | Version timestamp |
| AccountId | FK -> Accounts | |
| InstrumentId | FK -> Instruments | |
| Side | BUY / SELL | |
| Quantity | decimal(19,6) | |
| Price | decimal(19,6) | |
| TradeDate | date | |
| PayloadHash | binary(32) | SHA-256 of normalised business fields (account, ISIN, side, quantity, price, trade date). Detects conflicts. |
| ReceivedAtUtc | datetime2 | When we received it |

**IngestionLog**: one row for every message received (operational audit)
| Column | Type | Notes |
|---|---|---|
| IngestionId | bigint, PK | |
| ExternalRef, AsOf | | As sent |
| Outcome | Accepted / Correction / Duplicate / Ignored (stale) / Conflict / Rejected (invalid) | |
| TradeVersionId | FK, nullable | Set if a version was created |
| RejectionReason | nvarchar(200), nullable | e.g. "Unknown account ACC-999" |
| PayloadJson | nvarchar(max) | Raw message |
| CorrelationId, ReceivedAtUtc | | Links to Serilog logs |

Optional: FxRates, CashTransactions (not created yet).

### Column and schema details (agreed 2026-12-03)
- **Timestamps**: AsOf and ReceivedAtUtc are C# `DateTime` (UTC) stored as `datetime2(7)`, so two different as_of values are never merged. A converter marks values read back as UTC.
- **Dates**: TradeDate and PriceDate are C# `DateOnly` stored as `date`.
- **IngestionLog**: `ExternalRef nvarchar(50) NULL` and `AsOf datetime2(7) NULL`; null when missing or unusable, with the original kept in PayloadJson.
- **Side**: `varchar(4)`, `BUY` / `SELL`.
- **Outcome**: `varchar(20)`, `Accepted` / `Correction` / `Duplicate` / `Ignored` / `Conflict` / `Rejected`.
- **Database safeguards**: CHECK constraints for Quantity > 0, Price > 0 (TradeVersions and Prices) and the allowed Side and Outcome values. All foreign keys use Restrict (no cascade deletes).
- **Nullability**: all columns are NOT NULL except IngestionLog ExternalRef, AsOf, TradeVersionId and RejectionReason.
- **Keys**: InstrumentId, TradeVersionId and IngestionId are identity columns; AccountId is supplied.
- **Other types**: CorrelationId `nvarchar(64)`; Currency, BaseCurrency and Isin are fixed-length non-Unicode `char`.
- **Indexes**: the two unique indexes (Isin; ExternalRef + AsOf) plus EF's automatic foreign key indexes. Task 2 changed the TradeVersions indexes (see "Task 2: SQL artifact").

### Decisions
1. **Snapshot cutoff**: two parameters. `@AsOfDate` (business date: trades with TradeDate <= date, price on or before date) and `@KnownAt` (system time: only versions with AsOf <= KnownAt; defaults to now). Lets a past report be reproduced exactly as it looked before a later correction.
2. **Same AsOf, different payload**: **reject as a conflict** (409), log a warning, and record Outcome = Conflict with the payload in IngestionLog. Detected by comparing PayloadHash: same hash = duplicate, different hash = conflict. Hash normalised values, not raw JSON.

   | Outcome | When | HTTP |
   |---|---|---|
   | Accepted | New ExternalRef | 201 Created |
   | Correction | Later AsOf than the latest version | 200 OK |
   | Duplicate | Same ExternalRef + AsOf, same hash | 200 OK (`"outcome": "Duplicate"`); retries succeed quietly |
   | Ignored | Earlier AsOf than the latest version (stale) | 200 OK (`"outcome": "Ignored"`) |
   | Conflict | Same ExternalRef + AsOf, different hash | 409 Conflict |
   | Rejected | Invalid input | 400 / 422 |
3. **Corrections may change account or instrument**: accepted by the model. **Assessment assumption**, not what I would do in production (see Assumptions).
4. **Accounts table**: yes, with FK from TradeVersions.
5. **Precision**: decimal(19,6) for prices and quantities. (Money/FX sizes still to confirm.)

6. **Unknown AccountId or ISIN**: reject with **422** and record Outcome = Rejected with a reason in IngestionLog. Creating accounts and instruments is not this service's responsibility; they are reference data owned elsewhere (seeded for the assessment).

### Task 2: SQL artifact (decisions 2026-12-03)
- **Stored procedure** (not a view: it needs parameters `@AccountId`, `@AsOfDate`, `@KnownAt`).
- **Full precision** output; rounding happens in the API.
- **One result set** with a **total row**: `RowType` = INSTRUMENT / ACCOUNT, via GROUPING SETS. An account with no positions still returns an ACCOUNT row of 0.
- SQL kept as a readable `.sql` source file in the repo and deployed by a migration (`CREATE OR ALTER`), so `dotnet ef database update` still does everything.
- **Order of filtering**: pick the latest version per ExternalRef (known by @KnownAt) *before* filtering by account and trade date, because a correction can change either. Proven by TRX-2006 in the seed data.
- **Indexes** (approved 2026-12-03), defined in the EF configuration: new `(AccountId, ExternalRef, AsOf)`, which replaces the `AccountId` foreign key index; the unique `(ExternalRef, AsOf)` index now INCLUDEs `AccountId, InstrumentId, Side, Quantity, Price, TradeDate`. The migration rebuilds the unique index with `DROP_EXISTING = ON` so uniqueness is never absent. The Prices primary key is enough for the price lookup.

### Assumptions (copy to SOLUTION.md)
- **Value range**: the snapshot procedure's calculated values (market value, cost, P/L) are decimal(28,12), about 16 digits before the decimal point. A single position worth more than ~10^15 USD would overflow (500). Far beyond any real account; widening to decimal(38,12) would remove the limit.
- **SELL-only (short) positions** have no BUY to give a cost basis, so unit cost, cost and unrealised P/L are null; the position is still listed and counted in total market value. Total cost and total P/L cover positions with a cost basis, so for such an account total market value - total cost does not equal total P/L. Proper short-position accounting is beyond the brief (oversells are accepted, not managed).
- **Times without a time zone** (`as_of` with no `Z` or offset) are assumed to be UTC, as the brief says times are UTC. In production I would reject them with 400, because guessing a time zone in financial data causes off-by-hours errors. Times with an offset are converted to UTC.
- **Oversells**: a SELL larger than the current holding is accepted and logged as a warning; the position can go negative and shows in the snapshot. Enforcing trading rules belongs to the administration system (the system of record), not this service. A correction that reduces an earlier BUY can also make a position negative, so rejecting at ingestion couldn't guarantee non-negative positions anyway.
- **Unit cost** is the weighted average of all BUYs up to the snapshot date (total BUY cost / total BUY quantity). SELLs reduce quantity but not unit cost. This differs from a running average only when BUYs follow SELLs; chosen because it is set-based and easy to verify.
- **Missing price**: if an instrument has no price on or before the snapshot date, it is still listed (quantity, unit cost, cost) with null market value and unrealised P/L; the total covers priced instruments only and the response flags unpriced positions.
- **Seed data** is loaded with an EF migration (`HasData`). Seeded trade versions bypass ingestion, so they have no IngestionLog rows. See `docs/SEED_DATA.md`.
- **Known-at cutoff** compares with `AsOf` (upstream issue time), matching the brief. A stricter system-time view would use `ReceivedAtUtc`.
- **Corrections changing account or instrument** are accepted, and the position moves accordingly. This is a simplification for the assessment. In a real environment I would not allow it silently: changing who owns a trade or what was traded is usually handled as a cancel plus a new trade, and would be agreed with the upstream administration system and the business before implementing.


## 5. Build steps

Approach: data model first, then the Task 2 SQL, then the API. The data model is what makes re-sends, corrections and as-of cutoffs correct, and the SQL proves it before the API is built on top.

1. [x] **Design the data model on paper**: tables, keys, unique indexes, how versions are stored. Review before coding.
2. [x] **Solution skeleton**: Web API + test project, global.json, Git repo, first commit.
3. [x] **EF Core entities + first migration** (SQL Server in Docker).
4. [x] **Seed data** (designed in docs/SEED_DATA.md): an instrument, prices, and test trades that include a re-send and a later correction, so the SQL is tested beyond the happy path.
5. [x] **Work out expected numbers by hand** for the seed data (quantity, unit cost, market value, unrealised P/L).
6. [x] **Task 2 SQL**: stored procedure + index DDL, deployed through a migration. Check output against the hand-worked numbers.
7. [x] **Task 1 API: ingestion**: per docs/API_DESIGN.md (duplicate/correction handling, feature flag, Serilog logging, ProblemDetails, correlation ID, health).
8. [x] **Snapshot + audit endpoints**: snapshot calls the stored procedure (decided, see docs/API_DESIGN.md D2).
9. [x] **End-to-end test** (xUnit): submit, re-send, correct, snapshot.
10. [ ] **Demo and write-up**:
    - [x] .http demo
    - [ ] README.md, SOLUTION.md, video

Timebox: Task 2 is the hardest part; don't let it eat the time needed for the API.

## 6. Deliverables checklist
- [ ] GitHub repo (public, or shared with submissions@offerzen.com)
- [ ] README.md (how to run locally)
- [ ] SOLUTION.md (design and trade-offs)
- [ ] AI_USAGE.md (prompts and reasoning)
- [ ] Video demo, 5–10 min
