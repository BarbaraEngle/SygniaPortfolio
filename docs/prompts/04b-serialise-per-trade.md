# Prompt: serialise ingestion per trade reference

Context: you found that simultaneous messages with *different* as_of values for the same external_ref aren't serialised. An older message can be stored as a version instead of Ignored, and with the TradeCorrections flag off two simultaneous messages for a new reference can both be stored (a correction leaking past the flag). Fix it:

1. Make "read versions -> classify -> write" run inside **one transaction that holds an exclusive application lock per external_ref**: `sp_getapplock @Resource = 'trade:' + UPPER(external_ref), @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = <a few seconds>`. Upper-case the name, because external_ref comparisons in the database are case-insensitive.
2. Keep Application free of EF: e.g. add a method to `ITradeStore` that runs a delegate exclusively for one external_ref (begin transaction, take the lock, run, commit). The lock is released at commit or rollback.
3. Lock timeout: return 503 with ProblemDetails and log a Warning (the sender can retry). Don't hang.
4. Keep the existing 2601/2627 handling as a backstop, with a comment explaining why both exist.
5. Rejected/malformed messages that never reach classification don't need the lock.
6. Verify on a scratch database: (a) 10 simultaneous messages for one reference with **different** as_of values, flag on: the final latest version is the highest as_of, and every message that lost the race is Ignored (Stale), not stored; (b) the same with the flag off for a **new** reference: exactly one Accepted, the rest Ignored ("Corrections disabled" or "Stale"), none stored as a second version; (c) re-run the 13 cases from docs/prompts/04-ingestion.md to confirm nothing regressed.
7. Add a short note to docs/API_DESIGN.md (Processing, race condition) describing the lock. Then add an entry to AI_USAGE.md (read the last entry number first), suggest a commit message, and stop any process you started. Leave Docker Desktop running.
