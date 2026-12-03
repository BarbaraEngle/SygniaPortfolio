# Prompt: seed data

Read CLAUDE.md, docs/PLAN.md (section 4 and Assumptions) and docs/SEED_DATA.md. Implement the seed data exactly as specified in docs/SEED_DATA.md:

1. **Payload hash helper** (Domain): a static, deterministic function that computes the SHA-256 PayloadHash from the normalised business fields: AccountId, ISIN (upper case), Side (BUY/SELL), Quantity, Price and TradeDate (yyyy-MM-dd). Normalise decimals so 120 and 120.00 give the same hash (invariant culture, no trailing zeros). Join the fields with `|`. Ingestion will reuse this later, so a re-send of a seeded trade must produce the same hash. Add short XML comments explaining the normalisation.
2. **HasData** in the entity configurations (or a dedicated seed class in Infrastructure) for:
   - Accounts ACC-001 (Demo Investor) and ACC-002 (Seeded Investor), both USD
   - Instruments 1 = AAPL US0378331005 USD, 2 = MSFT US5949181045 USD
   - The prices in the Prices table of docs/SEED_DATA.md
   - The six ACC-002 trade versions, with explicit TradeVersionIds 1–6, UTC AsOf values, ReceivedAtUtc = AsOf + 1 minute, and PayloadHash from the helper
   - No IngestionLog rows and nothing for ACC-001
3. Create a new migration named `SeedData`. Don't change the InitialCreate migration.
4. Apply it to the Docker database, then verify with SQL queries: row counts per table, both versions of TRX-2002 present, and the latest version per ExternalRef for ACC-002 (ROW_NUMBER partitioned by ExternalRef, ordered by AsOf DESC).
5. Don't write the Task 2 stored procedure yet.
6. Add an entry to AI_USAGE.md (read the last entry number first; the Claude chat also writes to this file), suggest a commit message, and stop any process you started.
