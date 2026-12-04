# Prompt: block corrections that change the account or instrument

Read CLAUDE.md, SOLUTION.md (§4 and §11) and docs/API_DESIGN.md. **Decision change**: a correction may no longer change the account or the instrument of a trade. In production that is done as a cancellation plus a new trade, agreed with the administration system.

## Code
1. **Domain, `TradeVersionClassifier`**: when a message has a **later `as_of`** than the latest version (the Correction path) and its account or instrument differs from the latest version's, the outcome is **Rejected**, reason: "A correction cannot change the account or instrument; send a cancellation and a new trade." This check comes **before** the feature-flag check, so it applies with the flag on or off. Compare the stored AccountId (canonical casing) and InstrumentId, not the incoming text. Exact `as_of` matches (Duplicate/Conflict) and earlier `as_of` (Stale) are unchanged.
2. **Application/Api**: return **422** with ProblemDetails, log a Warning that names the old and new account/instrument, and write the IngestionLog row (Outcome Rejected, the reason, payload). Nothing is stored in TradeVersions.

## Stored procedure: simplify
Ingestion now guarantees that every version of a trade has the same account, so the procedure no longer needs to look at versions on other accounts. Simplify it (new migration, `CREATE OR ALTER`; keep the `.sql` file as the readable source):
1. Remove the `AccountRefs` CTE. `RankedVersions` reads the account's own versions directly: `WHERE AccountId = @AccountId AND AsOf <= @KnownAt`, with `ROW_NUMBER() OVER (PARTITION BY ExternalRef ORDER BY AsOf DESC)`.
2. **Keep the order "latest version first, then filter by trade date"**: `CurrentTrades` keeps rank 1 and only then applies `TradeDate <= @AsOfDate`. That is still needed for trade-date corrections (TRX-2006).
3. Everything after `CurrentTrades` stays as it is.
4. **Indexes**: make `IX_TradeVersions_AccountId_ExternalRef_AsOf` the covering index for this query (`INCLUDE (InstrumentId, Side, Quantity, Price, TradeDate)`), and return the unique `IX_TradeVersions_ExternalRef_AsOf` to a plain unique index without INCLUDE columns (its jobs are uniqueness and the ingestion lookup). Define both in the EF configuration and rebuild with `DROP_EXISTING = ON` in the migration. Re-measure logical reads on synthetic data, as before, and report the numbers. **Stop and show me the new procedure and index DDL before creating the migration.**
5. Update the header comment: the rules (assume no account moves, as enforced by ingestion), the CTE list and the index section.

## Docs
- docs/API_DESIGN.md: add the row to the outcomes table (later `as_of`, account or instrument changed: Rejected, 422, log) and a line under processing rules.
- SOLUTION.md: add the case to the §4 table and a bullet explaining why; in §11 replace the "Corrections changing account or instrument" row with the new rule and the assumption below; update §6 (procedure rules) and §7 (indexes and measured reads).
- db/StoredProcedures/README.md: add an **Assumptions** section: "A trade never moves to another account or instrument. Ingestion rejects such corrections (422); the administration system must cancel the trade and send a new one. The procedure therefore only reads the account's own trade versions. Data written another way (e.g. a manual fix) that moved a trade would give wrong results."
- docs/SEED_DATA.md, docs/GLOSSARY.md and the Code Q&A are fine as they are; don't touch files outside the repo.

## Verify (scratch database, then dropped; ACC-001 stays empty)
1. TRX-1001 accepted on ACC-001; a correction with a later as_of moving it to ACC-002: 422, nothing stored, IngestionLog Rejected with the reason.
2. A correction changing only the ISIN (to MSFT): 422.
3. A correction changing the account **only in letter case** (`acc-001`): still a normal Correction (not rejected).
4. A normal correction (quantity only): still 200 Correction.
5. Flag off + account change: 422 (not "Corrections disabled").
6. Re-send of the original after a rejected move: Duplicate.
7. The simplified procedure returns exactly the same results as before for SEED_DATA A, B and C, ACC-001 (empty) and ACC-002 on 2025-02-28, and TRX-2006 is still excluded in A and B.
8. `dotnet test` passes.

Then: add an entry to AI_USAGE.md (read the last entry number first), suggest a commit message, and stop any process you started. Leave Docker Desktop running.
