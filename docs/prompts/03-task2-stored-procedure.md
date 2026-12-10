**03 · Task 2: stored procedure**

| | |
|---|---|
| Used | 2026-12-03, about 12:10 |
| Written in | Claude chat ([AI_USAGE_LOG.md](../AI_USAGE_LOG.md) entries 049–051, index review 053) |
| Run by | Claude Code (entries 052, 054) |
| Purpose | Add the trade-date-correction seed trade, write usp_GetPortfolioSnapshot, propose indexes for approval, and check five cases against the hand-worked results. |
| Result | Procedure and indexes deployed by migration (unique index rebuilt with DROP_EXISTING after my review); all five cases matched. Found that GROUPING SETS returns no total row for an empty account, and fixed it. |

---
*Original prompt below, unchanged. References to sections of docs/PLAN.md describe that file as it was when the prompt was used.*

# Prompt: Task 2 stored procedure

Read CLAUDE.md, docs/PLAN.md (section 4, "Task 2" and Assumptions) and docs/SEED_DATA.md.

## Part 1: extra seed trade
Add TRX-2006 (two versions) to `PortfolioSeed` exactly as in docs/SEED_DATA.md: TradeVersionIds 7 and 8, PayloadHash from `TradePayloadHash`. Create a new migration `SeedTradeDateCorrection`. Don't edit existing migrations.

## Part 2: stored procedure `dbo.usp_GetPortfolioSnapshot`
Keep the readable source in `db/StoredProcedures/usp_GetPortfolioSnapshot.sql` (CREATE OR ALTER, with a header comment explaining parameters, rules and assumptions). Deploy it with a new migration `AddPortfolioSnapshotProcedure` (Up: the same SQL; Down: DROP PROCEDURE).

Parameters: `@AccountId nvarchar(20)`, `@AsOfDate date`, `@KnownAt datetime2(7) = NULL` (NULL means SYSUTCDATETIME()).

Logic: set-based, CTEs and window functions, no cursors or loops, no float:
1. Find the ExternalRefs with any version for @AccountId with AsOf <= @KnownAt.
2. Rank **all** versions of those ExternalRefs with AsOf <= @KnownAt: ROW_NUMBER() OVER (PARTITION BY ExternalRef ORDER BY AsOf DESC).
3. Keep rank 1 only, **then** filter AccountId = @AccountId and TradeDate <= @AsOfDate. (This order matters: a correction can change account or trade date.)
4. Per instrument: Quantity = BUY qty minus SELL qty; UnitCost = total BUY cost / total BUY qty (simple weighted average; SELLs don't change it). Leave out instruments whose quantity is 0.
5. Price: latest price with PriceDate <= @AsOfDate (OUTER APPLY TOP 1, so it seeks the Prices primary key). Return PriceDate used.
6. MarketValue = Quantity x Price; Cost = Quantity x UnitCost; UnrealisedPnl = MarketValue - Cost. If there is no price, MarketValue and UnrealisedPnl are NULL (the instrument is still listed).
7. One result set via GROUPING SETS: INSTRUMENT rows (ordered by Symbol) plus one ACCOUNT row with total MarketValue, total Cost, total UnrealisedPnl (priced instruments only) and UnpricedPositionCount. An account with no positions still returns an ACCOUNT row with totals of 0.
8. Columns: RowType, AccountId, InstrumentId, Isin, Symbol, Quantity, UnitCost, Price, PriceDate, MarketValue, Cost, UnrealisedPnl, UnpricedPositionCount, Currency ('USD'), AsOfDate, KnownAt.
9. Full precision, no rounding. Make sure division keeps at least 6 decimal places (unit cost 183.684211 and 398.333333 must not be truncated).

## Part 3: indexes
Propose and add, in the AddPortfolioSnapshotProcedure migration, the index(es) for this procedure's access paths (finding an account's ExternalRefs, ranking versions by ExternalRef/AsOf). Say whether the existing unique (ExternalRef, AsOf) index and the Prices primary key suffice, or what INCLUDE columns avoid key lookups. Explain each index in a comment in the .sql file. **Stop and show me the proposed index DDL with your reasoning before creating the migration.**

## Part 4: verify
Apply the migrations to Docker and run the procedure for:
- ACC-002, 2025-03-05, NULL (expected result A)
- ACC-002, 2025-03-03, NULL (expected result B)
- ACC-002, 2025-03-03, '2025-03-03T23:59:59' (expected result C)
- ACC-001, 2025-03-05, NULL (ACCOUNT row of 0)
- ACC-002, 2025-02-28, NULL (no trades yet: ACCOUNT row of 0)

Compare every number with docs/SEED_DATA.md and show me a table of expected vs actual. Confirm TRX-2006 is excluded in A and B (the filter-order check).

Then: add an entry to AI_USAGE.md (read the last entry number first), suggest a commit message, and stop any process you started.
