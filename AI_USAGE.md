# AI usage

I used AI tools throughout this assignment, as the brief allows.  This page summarises how I used them and the decisions that were mine.  The complete record of every prompt is in [docs/AI_USAGE_LOG.md](docs/AI_USAGE_LOG.md) (88 entries), and the longer prompts given to Claude Code are kept word for word in [docs/prompts/](docs/prompts/).

## How I worked

- **Claude (chat)** for learning the trading domain, talking through design options, writing the prompts, and reviewing every result.
- **Claude Code** for implementation.  Each prompt was written from decisions I had already made and recorded in the docs, and Claude Code had to verify its own work (builds, tests, SQL checks) before I reviewed it.
- **Decisions stayed with me**: the AI proposed options with trade-offs; I chose, and Claude Code was told to stop and ask rather than decide.
- **Nothing went in unchecked**: expected results were worked out by hand first, and the SQL, the API and the test had to match them.

## Time

Spread over three days (2–4 December 2026), with breaks.  A large share went into learning the trading domain, designing on paper before coding, and reviewing each step, rather than into writing code.

## Key decisions

| Topic | What the AI suggested or did | What I decided, and why |
| --- | --- | --- |
| Learning the domain | Explained trades, snapshots, cost basis and P/L from the brief's example | I had it build a [glossary](docs/GLOSSARY.md) and worked examples before designing anything, because I had not worked in trading before |
| .NET version | Pointed out that .NET 8 went out of support on 10 Nov 2026 | I asked the recruiter about .NET 10, had no reply, and used .NET 8 as the brief specifies |
| Database hosting | Suggested LocalDB, which I already had | I asked about Docker instead: LocalDB only runs on Windows, and reviewers may not |
| Running after a clone | Claude Code set the connection string up in user secrets | I noticed it was missing from the config: reviewers would not be able to run it, so the dev-only password is committed instead |
| Unknown account or ISIN | Offered reject or auto-create | Reject (422): "it is not the job of this code to create accounts" |
| SELL larger than the holding | Offered reject or accept | Accept and log a warning: enforcing trading rules is not this application's job |
| Correction moving a trade to another account | I first accepted it as an assessment simplification | I changed my mind once I understood the implications: such corrections are now rejected, as they should be a cancellation plus a new trade |
| Stored procedure | Recommended keeping the version that also followed trades across accounts, as a safeguard | I simplified it instead, so I can explain every step; the assumption is documented |
| `known_at` | Explained the edge case of a `known_at` before the snapshot date | I asked whether it was too complicated to explain, then had it rejected (400), and added input validation to the procedure as well, because it can be run on its own |
| Indexes | Claude Code proposed and measured them, then had to stop for approval | I had them reviewed in chat before approving; the review added rebuilding the unique index without a gap in uniqueness |

## Where the AI was wrong, or a problem was caught

- **GROUPING SETS**: the chat said an account with no trades would still get a total row.  Claude Code's test showed it doesn't, and it was fixed.
- **A race condition**: Claude Code found that simultaneous messages could bypass the corrections flag.  It was fixed with a per-trade lock and proven before and after.
- **A locked build**: Claude Code tried to force-stop a process that was holding the build's files.  I interrupted it until I had checked what the process was.

## What I didn't let the AI change

When the documentation was tidied, I kept the prompt files word for word, so the record shows what was actually asked.
