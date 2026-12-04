# usp_GetPortfolioSnapshot

Returns the positions and valuation of one account on a business date, in USD: quantity, unit cost, market value and unrealised P/L per instrument, plus an account total. It is what the API's snapshot endpoint calls, and it can be run on its own.

Source: [usp_GetPortfolioSnapshot.sql](usp_GetPortfolioSnapshot.sql). The header comment there explains every rule and index.

## Prerequisites
The database must exist with its schema and seed data. Follow steps 1–3 of the main [README](../../README.md) (`docker compose up -d --wait`, `dotnet tool restore`, `dotnet ef database update`). The migration `AddPortfolioSnapshotProcedure` creates the procedure; `SimplifyPortfolioSnapshotProcedure` and `ValidateSnapshotProcedureInputs` update it to the current version.

To deploy it by hand instead (e.g. after editing it), run the `.sql` file against the `Portfolio` database. It uses `CREATE OR ALTER`, so it can be run repeatedly.

## Assumptions
A trade never moves to another account or instrument. Ingestion rejects such corrections (422); the administration system must cancel the trade and send a new one. The procedure therefore only reads the account's own trade versions. Data written another way (e.g. a manual fix) that moved a trade would give wrong results.

## Connect
| Setting | Value |
|---|---|
| Server | `localhost,1433` (a comma, not a colon) |
| Authentication | SQL Server Authentication |
| User / password | `sa` / `Dev_Passw0rd!` (local development container only) |
| Database | `Portfolio` |
| Trust server certificate | Yes |

Any SQL client works: SSMS, Visual Studio's SQL Server Object Explorer (right-click the database, **New Query**), Azure Data Studio, or VS Code's SQL Server extension. Without installing anything, use `sqlcmd` inside the container:
```
docker compose exec sqlserver /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "Dev_Passw0rd!" -d Portfolio -Q "EXEC dbo.usp_GetPortfolioSnapshot @AccountId = 'ACC-002', @AsOfDate = '2025-03-05';"
```

## Parameters
| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `@AccountId` | `nvarchar(20)` | Yes | The account, e.g. `ACC-002` |
| `@AsOfDate` | `date` | Yes | **Which day's portfolio** (business time): trades with a trade date on or before it, valued at the latest price on or before it |
| `@KnownAt` | `datetime2(7)` | No | **Using what was known at which moment** (system time, **UTC**): only trade versions issued on or before it. NULL or omitted = now. Use it to reproduce a report exactly as it looked before later corrections |

**Dates and times when calling the procedure directly**
- Pass `@KnownAt` in **UTC with no offset**, e.g. `'2025-03-03T23:59:59'`. (The API converts offsets for you; the procedure doesn't.)
- A **date without a time** for `@KnownAt` (e.g. `'20251203'`) means **midnight, the start of that day**: nothing that arrived during the day is included. For "as reported at the end of the day", use `'2025-12-03T23:59:59'`.
- A **time given for `@AsOfDate`** is silently dropped: `'2025-03-03T15:30:00'` becomes 3 March, because the parameter is a `date`. (The API rejects a time in `date` instead.)
- `yyyyMMdd` (e.g. `'20250303'`) and `yyyy-MM-ddTHH:mm:ss` are read the same way whatever the server's language settings; avoid formats like `03/03/2025`.

## Examples
Expected results are worked out by hand in [docs/SEED_DATA.md](../../docs/SEED_DATA.md).

```sql
-- A: 5 March 2025, everything known now          -> total market value 36,740.00, P/L 902.50
EXEC dbo.usp_GetPortfolioSnapshot @AccountId = 'ACC-002', @AsOfDate = '2025-03-05';

-- B: 3 March 2025, as we know it now             -> 42,400.00, P/L 1,050.00
EXEC dbo.usp_GetPortfolioSnapshot @AccountId = 'ACC-002', @AsOfDate = '2025-03-03';

-- C: 3 March 2025, as reported on 3 March         -> 44,100.00, P/L 1,300.00
EXEC dbo.usp_GetPortfolioSnapshot @AccountId = 'ACC-002', @AsOfDate = '2025-03-03', @KnownAt = '2025-03-03T23:59:59';

-- No positions (ACC-001 before the demo, or a date before any trades) -> just an ACCOUNT row of 0
EXEC dbo.usp_GetPortfolioSnapshot @AccountId = 'ACC-001', @AsOfDate = '2025-03-05';
EXEC dbo.usp_GetPortfolioSnapshot @AccountId = 'ACC-002', @AsOfDate = '2025-02-28';
```
B and C have the same date but different totals: between them, a correction (TRX-2002) and a late trade (TRX-2005) arrived.

## Errors
The procedure checks its inputs before reading any trades, in this order, and raises the first error that applies:

| Number | Condition | Message |
|---|---|---|
| 50001 | `@AccountId` is NULL or blank | `AccountId is required.` |
| 50002 | `@AsOfDate` is NULL | `AsOfDate is required.` |
| 50003 | The account does not exist | `Account <id> does not exist.` |
| 50004 | `@KnownAt` is given and earlier than the start of `@AsOfDate` (00:00; exactly 00:00 is allowed) | `KnownAt cannot be earlier than AsOfDate.` |

The API checks the same things first and answers with 400 or 404, so these appear only when the procedure is called directly. Anything unexpected (such as an arithmetic overflow) is not caught: it arrives with SQL Server's own number and message.

## Result
One result set: one `INSTRUMENT` row per holding (ordered by symbol), then one `ACCOUNT` row with the totals.

| Column | INSTRUMENT row | ACCOUNT row |
|---|---|---|
| `RowType` | `INSTRUMENT` | `ACCOUNT` |
| `AccountId` | The account | The account |
| `InstrumentId`, `Isin`, `Symbol` | The instrument | NULL |
| `Quantity` | Bought minus sold (can be negative after an oversell) | NULL |
| `UnitCost` | Total BUY cost / total BUY quantity; NULL if there are no BUYs | NULL |
| `Price`, `PriceDate` | Latest price on or before `@AsOfDate`, and its date; NULL if none | NULL |
| `MarketValue` | Quantity x Price; NULL without a price | Total of priced holdings |
| `Cost` | Quantity x UnitCost | Total of priced holdings with a cost |
| `UnrealisedPnl` | MarketValue - Cost | Total |
| `UnpricedPositionCount` | NULL | Holdings left out of the totals because they have no price |
| `Currency` | `USD` | `USD` |
| `AsOfDate`, `KnownAt` | The parameters used (`KnownAt` filled in if NULL was passed) | Same |

## Notes
- **Full precision**: nothing is rounded (unit cost keeps 12 decimal places). The API rounds money to 2 decimals for its responses.
- Holdings with a quantity of exactly 0 are left out.
- `@KnownAt` affects trades only. Prices and reference data are used as they are now.
- A `@KnownAt` earlier than the snapshot date is rejected (error 50004), the same rule the API applies.
- No time zone conversion happens here: `@KnownAt` is compared directly with the UTC `AsOf` column.
