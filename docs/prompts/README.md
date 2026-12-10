# Prompts

The longer prompts I gave Claude Code, kept **word for word** as they were used. Each file starts with a short summary (when it was used, purpose, result, matching [AI_USAGE_LOG.md](../AI_USAGE_LOG.md) entries); the prompt text below it is unchanged.

Shorter prompts typed straight into Claude Code (for example the first scaffolding prompt and the index approval) are recorded in [AI_USAGE_LOG.md](../AI_USAGE_LOG.md).

| # | Prompt | Purpose | Result |
|---|---|---|---|
| 01 | [Connection string fix](01-connection-string-fix.md) | Run straight after cloning, no secrets setup | Dev password committed, user secrets removed |
| 02 | [Seed data](02-seed-data.md) | Reference data and ACC-002 history | Seeded; hashes verified in SQL Server |
| 03 | [Task 2: stored procedure](03-task2-stored-procedure.md) | Snapshot procedure and indexes | All five hand-worked cases matched |
| 04 | [Task 1: trade ingestion](04-ingestion.md) | POST /trades, logging, flag, health | 13 cases passed; race condition found |
| 04b | [Race-condition fix](04b-serialise-per-trade.md) | Serialise messages per trade | Race shown before, fixed after |
| 05 | [Snapshot and audit endpoints](05-snapshot-and-audit.md) | Snapshot via the procedure; audit trail | All values matched; two limits documented |
| 06 | [End-to-end test](06-end-to-end-test.md) | The one automated test | Passes; proven to fail when broken |
| 07 | [The .http demo](07-http-demo.md) | Demo for the video | Every request checked |

**How the prompts were made**: each was written in Claude chat from decisions I had already made (recorded in the docs at the time), then run in Claude Code, which verified its work and logged it. I reviewed each result before moving on; see the "review" entries in [AI_USAGE_LOG.md](../AI_USAGE_LOG.md).
