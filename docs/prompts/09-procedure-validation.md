# Prompt: input validation in the stored procedure

Read CLAUDE.md, db/StoredProcedures/README.md and db/StoredProcedures/usp_GetPortfolioSnapshot.sql. The procedure can be run on its own (not only through the API), so it should check its own inputs and fail clearly. Add, at the start of the procedure, before any query:

1. `@AccountId` NULL or blank: `THROW 50001, 'AccountId is required.', 1;`
2. `@AsOfDate` NULL: `THROW 50002, 'AsOfDate is required.', 1;`
3. Unknown account (not in dbo.Accounts): `THROW 50003, 'Account <id> does not exist.', 1;` (build the message in a variable). Today it silently returns an ACCOUNT row of 0, which looks like a real empty account.
4. `@KnownAt` given and earlier than the start of `@AsOfDate` (00:00): `THROW 50004, 'KnownAt cannot be earlier than AsOfDate.', 1;`, the same rule the API applies.

Rules:
- Use `THROW` (not RAISERROR) with error numbers 50001–50004, and keep the checks simple `IF ... THROW` statements; no TRY/CATCH around the query (unexpected errors such as an overflow should reach the caller unchanged, with their original message).
- Keep `SET NOCOUNT ON` first. Default `@KnownAt` to now only after the checks.
- The API already checks all four before calling, so its behaviour must not change (404/400 stay as they are). These errors only appear when the procedure is called directly.
- Deploy with a new migration (`CREATE OR ALTER`), keeping the `.sql` file as the readable source; update the header comment (a short "Validation" section).
- db/StoredProcedures/README.md: add an **Errors** section (a table: number, condition, message) and replace the note saying the procedure allows an earlier KnownAt. SOLUTION.md §6: one line saying the procedure validates its inputs.

Verify (scratch database, then dropped):
- Each of the four errors, called directly with sqlcmd, shows the expected number and message.
- SEED_DATA results A, B and C, ACC-001 (empty: ACCOUNT row of 0) and ACC-002 on 2025-02-28 are unchanged.
- The API's 404 (unknown account) and 400 (missing date, early known_at) responses are unchanged.
- `dotnet test` passes.

Then: add an entry to AI_USAGE.md (read the last entry number first), suggest a commit message, and stop any process you started. Leave Docker Desktop running.
