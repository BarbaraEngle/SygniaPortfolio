# AI Usage Log

I used AI tools while working on this assignment, as the brief allows.
This log records the prompts I used, what came back, and what I
decided to keep, change or reject, and why.

Tools: Claude (claude.ai chat) for planning and review; Claude Code for implementation.
The longer prompts given to Claude Code are kept word for word in [docs/prompts/](docs/prompts/).

## At a glance
| Entries | Stage |
|---|---|
| 001–016 | Reading the brief, learning the domain, choosing technologies and security approach |
| 017–025 | Architecture, data model decisions, setting up the repository and Claude Code |
| 026–042 | Building the skeleton and first migration; environment fixes (connection string, locked files, SQL instance) |
| 043–048 | Seed data and hand-worked expected results |
| 049–054 | Task 2: stored procedure and indexes |
| 055–060 | Task 1 design: feature flag, oversells, time zones, API design |
| 061–065 | Task 1 build: ingestion, race-condition fix, snapshot and audit endpoints |
| 066–070 | End-to-end test and .http demo |
| 071– | Documentation clean-up and write-up |

---

## Entry template
**Date / time:**
**Tool:**
**Prompt:** (verbatim or close to it)
**What it produced:** (one or two lines)
**What I did with it:** kept / changed / rejected
**Why:** (your reasoning, which is the part reviewers care about)

---

## 001 · 2026-12-02 17:54 · Claude chat · First read of the brief
**Prompt:** Uploaded the assignment PDF and the Sygnia Senior .NET Developer job description, with no other instructions.
**What it produced:** A summary of both tasks and the deliverables. It asked how I wanted help (build it, design plan, review my work, or video prep) and what I had installed locally. I chose "Review my work" and told it I have SQL Server / LocalDB and the .NET 11 SDK. It then listed the areas a reviewer would likely check: event log vs current state, idempotency keyed on `as_of`, a unique index for concurrent re-sends, as-of cutoffs, feature-flag rollback behaviour, decimal precision, and testing against real SQL Server rather than EF InMemory.
**What I did with it:** 
**Why:** 

## 002 · 2026-12-02 17:58 · Claude chat · Checking the .NET version requirement
**Prompt:** "Please review the documents for me, I thought it said C# on .Net 8 or later." (I also pasted the OfferZen invitation email.)
**What it produced:** Confirmed that the brief specifies .NET 8 only, in two places, and that neither the email nor the JD says "or later". It pointed out that .NET 8 reached end of support on 10 Nov 2026 and that .NET 10 is the current LTS. It suggested asking the recruiter whether .NET 10 is acceptable and falling back to .NET 8 as written if no answer came. It also flagged the email's requirement to include the AI prompts used.
**What I did with it:** 
**Why:** 

## 003 · 2026-12-02 18:04 · Claude chat · Setting up this log
**Prompt:** "I am just getting ready now, but when I start I would like to keep a running log. I was thinking of switch to Claude Code when I begin the actual coding. I will get a plan and small requirements spec here. Will a single file be saved to this project folder?" Follow-up: "what do you mean 'with a template'", then "okay, thank you. please do that."
**What it produced:** A recommendation to keep the log in the repo root, not in the claude.ai Project, so Claude Code can see it and it is submitted with the code. It also suggested putting the plan and spec in `docs/PLAN.md` and `docs/SPEC.md`, telling Claude Code explicitly to append to this log, and watching for OneDrive file locks on `.git`, `bin` and `obj`. Then it created this file.
**What I did with it:** 
**Why:** 

## 004 · 2026-12-02 18:41 · Claude chat · Starting the plan
**Prompt:** "I have just reread the assignment specification. Here a my initial thoughts. Can we include them in a plan.md. 1. I have not ever worked in trading so: I need to find out what a trade includes. 2. I need to investigate what a daily portfolio snapshot means."
**What it produced:** Created `docs/PLAN.md`. My two points are the first section, "Understand the domain". It also added sections for open questions (the .NET version), design, build steps, and a deliverables checklist taken from the brief.
**What I did with it:** 
**Why:** 

## 005 · 2026-12-02 18:42 · Claude chat · Learning the trading domain
**Prompt:** "Yes please. I get that it is to do with currencies?" (in reply to the offer to explain trades and daily portfolio snapshots)
**What it produced:** A correction: trades here are mainly about buying and selling shares, and currency only matters for the optional FX part. It explained each trade field, the difference between trade_date and as_of, how re-sends differ from corrections, and what positions, market value and unrealised P/L mean. It worked an example from the brief's data: market value $22,320.00, cost $22,248.00, unrealised P/L +$72.00. It added these notes to `docs/PLAN.md`.
**What I did with it:** 
**Why:** 

## 006 · 2026-12-02 18:45 · Claude chat · Clarifying "security"
**Prompt:** "What do you mean by security"
**What it produced:** An explanation that in finance a "security" is a tradeable investment, such as a share, bond or fund unit, and has nothing to do with IT security. The brief's "instrument" means the same thing, and an ISIN identifies one security.
**What I did with it:** 
**Why:** 

## 007 · 2026-12-02 18:47 · Claude chat · Domain glossary
**Prompt:** "Could we create a dictionary table, listing these domain phrases?"
**What it produced:** `docs/GLOSSARY.md`, a table of the trading terms from the brief grouped into trades and instruments, versions/re-sends/corrections, portfolio and valuation, and currency and cash. Each term has a plain-language meaning and where it appears in the assignment. It also linked the glossary from `docs/PLAN.md`.
**What I did with it:** 
**Why:** 

## 008 · 2026-12-02 18:49 · Claude chat · Technology table
**Prompt:** "Great. Could we also have a table that lists the technologies we are going to use?"
**What it produced:** A "Technologies" section in `docs/PLAN.md`. Each technology is marked Required (named in the brief), Proposed (to confirm) or Optional. Proposed: EF migrations, Serilog, Microsoft.FeatureManagement, Swagger, xUnit + WebApplicationFactory, LocalDB for tests (not EF InMemory; no Docker), and a .http/PowerShell demo. Optional: Blazor UI.
**What I did with it:** 
**Why:** 

## 009 · 2026-12-02 18:51 · Claude chat · Confirming technology choices
**Prompt:** "EF Core migrations - yes / logs - Serilog / I will need to find out more about Microsoft.Feature Management. This is the first I have heard about it. / Swagger (Open AI) - yes / xUnt - Yes / .http file for demo."
**What it produced:** Updated the Technologies table in `docs/PLAN.md`: EF migrations, Serilog, Swagger, xUnit and the .http demo are marked Decided, and the feature flag is marked To research, with a matching item under Open questions. It clarified that Swagger is OpenAPI (an API description standard), not OpenAI, and gave a short introduction to Microsoft.FeatureManagement.
**What I did with it:** 
**Why:** 

## 010 · 2026-12-02 18:54 · Claude chat · Time and precision rules
**Prompt:** "Also to be noted - Time is in ISO 8601 UTC and currencies rounded to 2 decimals in responses. The spec says use the precision you consider appropriate internally and document it. I need to investigate that."
**What it produced:** A "Rules from the brief" list under Open questions in `docs/PLAN.md`, with two research items: internal precision, and handling UTC time. It also suggested points to look into: C# decimal vs double, SQL decimal(p,s) sizes, rounding mode, and DateTimeOffset/DateOnly vs datetime2/date.
**What I did with it:** 
**Why:** 

## 011 · 2026-12-02 18:56 · Claude chat · Precision approach
**Prompt:** "Precision - it states that it can be rounded in responses. So the database entries will be precise and only rounded for sending."
**What it produced:** Agreed and recorded the decision in `docs/PLAN.md`: full precision in storage and calculations, rounding to 2 decimals only in API responses. It noted three things still to decide: how much precision "precise" means (a SQL decimal column still has a fixed scale), the rounding rule, and whether the Task 2 SQL rounds its output.
**What I did with it:** 
**Why:** 

## 012 · 2026-12-02 18:56 · Claude chat · Understanding cost basis
**Prompt:** "I also need to understand what the line Cost bases can be simplied means."
**What it produced:** An explanation of cost basis (what was paid for the shares still held) and of why the brief suggests average cost per instrument per account rather than lot-based methods like FIFO. A worked example (BUY 100 @ $10, BUY 100 @ $20, SELL 50 @ $25) shows average cost giving $15.00 unit cost and $500 realised P/L, while FIFO gives $16.67 and $750. It noted that SELLs don't change the average, raised the open questions of oversells and resetting at zero, and pointed out that corrections favour calculating from the trade history. Added to `docs/PLAN.md`.
**What I did with it:** 
**Why:** 

## 013 · 2026-12-02 19:00 · Claude chat · Build order
**Prompt:** "I would like to start with the SQL Deep dive. That would mean designing and implementing the entities and database setup first. Do you agree that this is a good approach?"
**What it produced:** Agreement, with caveats. Data-first suits this assignment because correctness depends on the data model. The caveats: seed data must include a re-send and a correction so the SQL is tested beyond the happy path; work out expected numbers by hand first; timebox Task 2; and decide whether the snapshot endpoint reuses the stored procedure. It wrote a 10-step build order into `docs/PLAN.md`.
**What I did with it:** 
**Why:** 

## 014 · 2026-12-02 19:03 · Claude chat · Security approach
**Prompt:** "Security is very important. Do I include a IDP? I need to use SQL Security for the database, because I cannot assume that this is on Windows."
**What it produced:** A recommendation not to integrate a full identity provider. The brief doesn't ask for one and it makes the project harder for reviewers to run. Instead: no auth or a simple API key, plus a production design in SOLUTION.md (OAuth2 client credentials via an IdP). It pointed out that LocalDB is itself Windows-only, so the connection string should come from configuration, with a SQL-auth example in the README for Docker/Linux/macOS and passwords kept in user-secrets or environment variables. Added a Security section to `docs/PLAN.md`.
**What I did with it:** 
**Why:** 

## 015 · 2026-12-02 19:05 · Claude chat · LocalDB vs Docker
**Prompt:** "Is LocalDB stated in the spec? Maybe we could use Docker?"
**What it produced:** Confirmed that the brief only says "SQL Server"; LocalDB was Claude's suggestion because I already had it installed. It compared Docker (cross-platform, one `docker compose up` for reviewers, SQL auth, enables Testcontainers) with LocalDB (no install, but Windows only). It suggested Docker as the main path, with the connection string kept configurable so LocalDB still works. The Database and Test database rows in `docs/PLAN.md` now say "to decide" and "real SQL Server".
**What I did with it:** 
**Why:** 

## 016 · 2026-12-02 19:06 · Claude chat · Docker confirmed
**Prompt:** "I have Docker already installed."
**What it produced:** Updated `docs/PLAN.md`: SQL Server in Docker via docker-compose is the decided local setup, with LocalDB as a configurable Windows fallback, and Testcontainers for SQL Server is the decided test database. It suggested checking that Docker Desktop runs Linux containers before starting.
**What I did with it:** 
**Why:** 

## 017 · 2026-12-03 08:53 · Claude chat · Architecture and switching to Claude Code
**Prompt:** "I am going to use Clean Architecture for the solution. So, the first thing I need to do is create an empty solution file. Do I switch to Claude Code now, and then come back here for questions?"
**What it produced:** Agreed to use Claude Code for implementation and this chat for design questions and reviews. It suggested a lean Clean Architecture (Domain, Application, Infrastructure, Api, plus tests) sized to a 4-hour brief, a CLAUDE.md that points Claude Code to the plan, glossary and logging rules, and keeping the data-model design step before the EF code.
**What I did with it:** 
**Why:** 

## 018 · 2026-12-03 08:59 · Claude chat · CLAUDE.md for Claude Code
**Prompt:** "Okay." (agreeing to the offer to write a CLAUDE.md before switching to Claude Code)
**What it produced:** `CLAUDE.md` in the repo root. It points Claude Code to the plan, glossary and brief; lists the decided technologies (.NET 8 pinned to SDK 8.0.422, Docker SQL Server with SQL auth, EF migrations, Serilog, Swagger, xUnit + Testcontainers, lean Clean Architecture) and the data rules (UTC, decimal, round only in responses). It tells Claude Code to stop and ask before making undecided design choices, not to create entities before the data model is agreed, and to append to `AI_USAGE.md` after each step, leaving my reasoning fields blank.
**What I did with it:** 
**Why:** 

## 019 · 2026-12-03 09:00 · Claude chat · First data model proposal
**Prompt:** "You are correct. I should do the sketch first. How would you see it?"
**What it produced:** A proposed data model: Instruments, Prices, an append-only TradeVersions table (unique on ExternalRef + AsOf, with the current version chosen as the latest AsOf), and an IngestionLog recording every message received with its outcome. FX and cash are optional. It walked through the brief's example (initial, re-send, correction), compared append-only versions with a current-plus-history design, and listed decisions for me to make: the snapshot's as-of cutoff meaning, whether corrections can change account/instrument, same-AsOf-different-payload, and whether to have an Accounts table.
**What I did with it:** 
**Why:** 

## 020 · 2026-12-03 09:14 · Claude chat · Data model decisions
**Prompt:** "1. Use the parameter - the fuller version. 2. Please elaborate? 3. In this model it will work, but please log as an assumption made because of this being an assessment, not what you would do in a real environment. 4. An Account table 5. Yes, I agree"
**What it produced:** Recorded the agreed data model in `docs/PLAN.md` (Accounts, Instruments, Prices, TradeVersions, IngestionLog) and decisions 1, 3, 4 and 5. Decision 3 went into a new Assumptions list for SOLUTION.md, marked as an assessment simplification. It explained the same-AsOf-different-payload case: the options (first wins, last wins, reject as conflict), detecting it with a hash of normalised business fields, and suggested HTTP status codes per outcome. It also raised a new question: how to handle an unknown account or ISIN.
**What I did with it:** 
**Why:** 

## 021 · 2026-12-03 09:17 · Claude chat · Conflict handling decided
**Prompt:** "Yes - reject as a conflict."
**What it produced:** Updated `docs/PLAN.md`: same ExternalRef + AsOf with different contents is rejected with 409 and logged as Conflict. TradeVersions gains a PayloadHash column (SHA-256 of normalised business fields). The IngestionLog outcomes are now Accepted, Correction, Duplicate, Ignored, Conflict and Rejected, and an outcome-to-HTTP-status table was added.
**What I did with it:** 
**Why:** 

## 022 · 2026-12-03 09:18 · Claude chat · Unknown account or ISIN
**Prompt:** "Answer to your new question - reject it with 422. It is not the job of this code to create accounts."
**What it produced:** Recorded decision 6 in `docs/PLAN.md`: an unknown account or ISIN is rejected with 422 and logged in IngestionLog as Rejected. IngestionLog gained a RejectionReason column. The data model is marked as agreed.
**What I did with it:** 
**Why:** 

## 023 · 2026-12-03 09:23 · Claude chat · Claude Code refresher
**Prompt:** "Now I need a quick refresher on using Claude Code. Can you walk me through getting started with this project and choosing the correct options?"
**What it produced:** A walkthrough based on the official Claude Code docs: install/check on Windows, start it from the Sygnia folder in the VS Code terminal, skip /init because CLAUDE.md already exists, start in plan mode for the first task, then use manual mode to approve each step and review with git diff. It also covered useful commands (Esc, /clear, /help) and what to check after each session.
**What I did with it:** 
**Why:** 

## 024 · 2026-12-03 09:34 · Claude chat · Where the code lives
**Prompt:** "Should I create a separate folder for code? or should I leave everything in the main Sygnia folder?"
**What it produced:** A recommendation for a separate repo folder outside OneDrive (e.g. C:\dev\sygnia-portfolio) that holds only what gets submitted: code, CLAUDE.md, AI_USAGE.md and docs/. The OneDrive Sygnia folder keeps the application material (brief, JD, emails). This avoids OneDrive file locks on bin/obj/.git, and the PDFs can't be committed by accident. CLAUDE.md would need to point to the brief's new location.
**What I did with it:** 
**Why:** 

## 025 · 2026-12-03 09:39 · Claude chat · Moving to the repo folder
**Prompt:** "I have created a new folder called c:\Dev\Sygnia"
**What it produced:** Copied `CLAUDE.md`, `AI_USAGE.md` and `docs/` from the OneDrive Sygnia folder into `C:\Dev\Sygnia`, which is now the repo. Updated `CLAUDE.md` to give the brief's full OneDrive path and say it must not be copied into the repo. The OneDrive copies are left in place as a backup.
**What I did with it:** 
**Why:** 


## 026 · 2026-12-03 09:49 · Claude Code · Planning the skeleton and data layer
**Prompt:** "Read CLAUDE.md and docs/PLAN.md. Plan the following: create the solution and the five projects (Domain, Application, Infrastructure, Api, Tests) with global.json, .gitignore (excluding the two Sygnia PDFs, bin/, obj/ and secrets) and docker-compose.yml for SQL Server. Then implement the entities and DbContext from the agreed data model in PLAN.md section 4 and create the first migration. No seed data or endpoints yet." Follow-up: answered four questions (DateTime + datetime2(7); nullable typed ExternalRef/AsOf in IngestionLog; enums as readable strings; CHECK constraints and no cascade deletes) and approved the plan.
**What it produced:** A plan, after asking about four details the data model did not cover. The decisions were added to `docs/PLAN.md` section 4, the "Time" open item was closed, and build step 3 now says SQL Server in Docker instead of LocalDB.
**What I did with it:** 
**Why:** 

## 027 · 2026-12-03 09:49 · Claude Code · Repository files
**Prompt:** Same prompt as 026 (approved plan, step 2).
**What it produced:** `global.json` (SDK 8.0.422, latestFeature), `.gitignore` (.NET template plus PDFs, the job description, bin/, obj/, secrets), `docker-compose.yml` for SQL Server 2022 with the SA password read from `.env`, and `.env.example`.
**What I did with it:** 
**Why:** 

## 028 · 2026-12-03 09:52 · Claude chat · Connection string vs user secrets for reviewers
**Prompt:** "User secrets for storing the connection string. How will the people assessing my work be able to use it?"
**What it produced:** It explained that user secrets are stored per machine, so reviewers wouldn't have them. Its recommendation: the local Docker SQL Server password is a throwaway dev value, not a real secret, so put it in appsettings.Development.json (matching docker-compose), keep appsettings.json free of credentials, and allow overrides via user-secrets or environment variables. Testcontainers generates its own password for tests. Alternative: a gitignored .env file with a committed .env.example. Document the production approach (Key Vault / environment variables / managed identity) in SOLUTION.md, and use a password that meets SQL Server's complexity rules.
**What I did with it:** 
**Why:** 

## 029 · 2026-12-03 09:55 · Claude chat · No user secrets
**Prompt:** "So I don't need user secret in this scenario?"
**What it produced:** Confirmed that user secrets aren't needed: the dev-only Docker password goes in `docker-compose.yml` and `appsettings.Development.json`, environment variables can still override it, and Testcontainers handles the tests. Updated the Database auth item in `docs/PLAN.md` and the SQL Server line in `CLAUDE.md` to match.
**What I did with it:** 
**Why:** 

## 030 · 2026-12-03 09:55 · Claude Code · Solution and projects
**Prompt:** Same prompt as 026 (approved plan, step 3).
**What it produced:** `Portfolio.sln` with Domain, Application, Infrastructure, Api and Tests projects and their references. Removed the template samples, added EF Core 8.0.34 packages and a local `dotnet-ef` 8.0.34 tool manifest.
**What I did with it:** 
**Why:** 

## 031 · 2026-12-03 09:55 · Claude Code · Entities and DbContext
**Prompt:** Same prompt as 026 (approved plan, step 4).
**What it produced:** Entities and enums in Domain; `PortfolioDbContext`, entity configurations, UTC and BUY/SELL converters and `AddInfrastructure` in Infrastructure. The connection string comes from user-secrets or an environment variable.
**What I did with it:** 
**Why:** 

## 032 · 2026-12-03 09:55 · Claude Code · First migration and verification
**Prompt:** Same prompt as 026 (approved plan, step 5 and verification).
**What it produced:** Migration `InitialCreate`, applied to SQL Server in Docker (random local password in `.env` and user-secrets). Checked columns, indexes, check constraints and foreign keys; a duplicate (ExternalRef, AsOf), a zero quantity and deleting a referenced account were all rejected. Build had 0 warnings and 0 errors, Swagger returned 200, and there are no tests yet.
**What I did with it:** 
**Why:** 

## 033 · 2026-12-03 09:56 · Claude chat · History of user secrets
**Prompt:** "Also, isn't user secret relatively new? Did it exist in .Net 8?"
**What it produced:** Explained that user secrets (the Secret Manager) have existed since ASP.NET Core 1.0 in 2016, so .NET 8 fully supports them. It is classic .NET Framework that lacks them built in (4.7.1+ can add them through configuration builders). It noted that this ties into the .NET Framework 4.8 vs modern .NET comparison the brief asks for in SOLUTION.md.
**What I did with it:** 
**Why:** 

## 034 · 2026-12-03 09:57 · Claude chat · Switching to Visual Studio
**Prompt:** "I would like to work in Visual Studio. How would this affect my setup now?"
**What it produced:** The effects on the setup: Claude Code has no Visual Studio extension, so run it in a separate terminal and set VS to reload externally changed files (and save before Claude edits); keep VS updated for SDK 8.0.4xx; .http files and Test Explorer work natively; use the dotnet CLI (not Package Manager Console) for migrations so the README works anywhere; avoid VS Docker orchestration projects; and create a classic .sln with the pinned SDK. Added a Tooling section to `CLAUDE.md` and an IDE row to the technology table in `docs/PLAN.md`.
**What I did with it:** 
**Why:** 

## 035 · 2026-12-03 10:02 · Claude chat · Connection string missing from appsettings.Development.json
**Prompt:** "The connection string doesn't appear in appsettings.development.json."
**What it produced:** A review of what Claude Code built. It had followed the earlier user-secrets/.env approach (its session started before decision 029 was made), so the connection string is only in my local user secrets and the SA password only in a gitignored `.env`. A reviewer who clones the repo would have neither, and the app would not start. It gave a prompt for Claude Code to align with the decision: a fixed dev password in docker-compose and appsettings.Development.json, UserSecretsId removed, local user secrets cleared, and the Docker volume recreated, because SQL Server keeps the old SA password in its existing volume. It also renumbered this log, because chat and Claude Code entries written at the same time had duplicate numbers (now 001–035 in order).
**What I did with it:** 
**Why:** 

## 036 · 2026-12-03 10:05 · Claude chat · Pasting prompts into Claude Code
**Prompt:** "I can't copy and paste the prompt into the developer powershell prompt?"
**What it produced:** Saved the prompt as `docs/prompts/01-connection-string-fix.md`, so Claude Code can be told to follow the file. That avoids multi-line pasting and keeps a record of the exact prompt. It also gave alternatives: Windows Terminal with Ctrl+V or right-click, or Shift+Enter for new lines when typing.
**What I did with it:** 
**Why:** 

## 037 · 2026-12-03 10:13 · Claude chat · Claude Code wanted to kill a process
**Prompt:** Shared a screenshot. Claude Code's build was blocked by a process (PID 18936) holding the API's DLLs. It identified the process as a leftover of its own smoke test on port 5099 and tried `Stop-Process -Force`; I interrupted it.
**What it produced:** Explained that a running copy of the API locks its DLLs, which blocks the build. Stopping a leftover test run is safe, but first check it isn't my own Visual Studio debug session (if it is, stop debugging with Shift+F5). It gave a command to confirm what PID 18936 is and suggested asking Claude Code to stop its test runs when it finishes them.
**What I did with it:** 
**Why:** 

## 038 · 2026-12-03 10:22 · Claude chat · Locked process and bin/obj folders
**Prompt:** "I'm getting frustrated now. I cannot stop it and I cannot delete the bin and obj folders to continue."
**What it produced:** Steps to release the locks, in order: close Visual Studio and Claude Code, shut down the .NET build servers, force-stop every dotnet/Portfolio.Api process (from an Administrator PowerShell if access is denied), use Task Manager's "End process tree", and restart Windows as a last resort. Then delete bin/obj and rebuild. It reassured me that no code or data is at risk.
**What I did with it:** 
**Why:** 

## 039 · 2026-12-03 10:30 · Claude Code · Connection string fix verified
**Prompt:** "The locked process is gone. Continue with docs/prompts/01-connection-string-fix.md from step 4."
**What it produced:** Confirmed steps 1–3 were in place, recreated the Docker volume and applied `InitialCreate` to the new database. Build had 0 warnings and 0 errors (no tests yet). The API started in Development with no user secrets or `.env`, Swagger returned 200, and it was stopped afterwards. Also fixed a line break in `Portfolio.Api.csproj`.
**What I did with it:** 
**Why:** 


## 040 · 2026-12-03 10:31 · Claude Code · README run steps
**Prompt:** "No, README steps" (in reply to whether the API should apply migrations automatically at startup in Development).
**What it produced:** `README.md` with prerequisites, the run steps (docker compose, tool restore, `dotnet ef database update`, `dotnet run`) and configuration notes. Recorded in `docs/PLAN.md` that the API does not migrate at startup. Ran the four commands (database already up to date); Swagger returned 200 and the API was stopped.
**What I did with it:** 
**Why:** 

## 041 · 2026-12-03 10:46 · Claude chat · Connecting from SQL Server Object Explorer
**Prompt:** "Everything seems in place except that I cannot connect to the database via the Sql Server Explorer in Visual Studio."
**What it produced:** Checked that docker-compose and appsettings.Development.json match (sa / Dev_Passw0rd! on localhost,1433). Gave the connection dialog settings: `localhost,1433` with a comma, SQL Server Authentication, and Trust Server Certificate ticked. Listed the likely causes in order: certificate/encryption, the container not running or not healthy, and a locally installed SQL Server instance already using port 1433 (with the fix of mapping Docker to another port, e.g. 14333).
**What I did with it:** 
**Why:** 

## 042 · 2026-12-03 10:46 · Claude chat · Wrong SQL Server instance
**Prompt:** Shared a screenshot of the VS Connect dialog (Server Name `localhost`, SQL auth `sa`, database Portfolio, Encrypt Mandatory, Trust Server Certificate ticked).
**What it produced:** It spotted that the dialog lists a local default SQL Server instance (DESKTOP-GINCU3R). `localhost` without a port connects to that Windows instance rather than to Docker. The fix is to set Server Name to `localhost,1433` (or `tcp:127.0.0.1,1433`), which forces TCP to the Docker container. As an optional safeguard it suggested moving Docker to port 14333 so the two instances can never clash.
**What I did with it:** 
**Why:** 

## 043 · 2026-12-03 10:48 · Claude chat · Review of skeleton, entities and first migration
**Prompt:** "It's working and looks good. Please review."
**What it produced:** A review of the code against `docs/PLAN.md`. Everything agreed is implemented, with no blocking issues. Strengths it noted: immutable `init` properties on the append-only tables, the unique (ExternalRef, AsOf) index, DB check constraints, BUY/SELL and outcomes stored as readable strings, DateOnly to date, a UTC converter, and a clean Git index. Suggestions: the composite index for the snapshot query belongs to Task 2; the global decimal(19,6) convention needs overriding for FX rates; non-UTC input should be rejected at the API rather than silently assumed UTC; an IngestionLog lookup index; updating the test packages when the test is written; descriptive commit messages instead of VS defaults; and committing AI_USAGE.md. Ticked build steps 1–3 in PLAN.md.
**What I did with it:** 
**Why:** 

## 044 · 2026-12-03 10:50 · Claude chat · Seed data and expected results
**Prompt:** "yes" (to designing the seed data and hand-worked expected numbers)
**What it produced:** `docs/SEED_DATA.md` (draft) with: two accounts (ACC-001 empty for the demo and test, ACC-002 with seeded history), AAPL and MSFT with prices that have deliberate gaps, and ACC-002 trade versions including a correction and a late-arriving trade. It worked out expected snapshots for three cutoffs (A: all known; B: 3 March known now; C: 3 March as known on 3 March) and the ACC-001 demo flow. Open decisions: seeding method, average-cost variant, and handling a missing price.
**What I did with it:** 
**Why:** 

## 045 · 2026-12-03 11:29 · Claude chat · Glossary additions
**Prompt:** "yes, please add them." (adding terms that came up after the glossary was written)
**What it produced:** Added six terms to `docs/GLOSSARY.md`: reference data (under trades and instruments), and stale/ignored message, conflict, payload hash, known-at cutoff and late-arriving trade (under versions, re-sends and corrections). Each has a plain-language meaning and where it appears in the assignment.
**What I did with it:** 
**Why:** 

## 046 · 2026-12-03 11:37 · Claude chat · Seed data decisions
**Prompt:** "Decisions. 1. Yes to EF migration with HasData 2. Simple version 3. Yes, show it with a null market value."
**What it produced:** Finalised `docs/SEED_DATA.md` with the three decisions. It added four assumptions to `docs/PLAN.md` for SOLUTION.md: unit cost as the weighted average of BUYs, the missing-price rule, seed data bypassing ingestion, and the known-at cutoff using AsOf. It wrote the Claude Code prompt `docs/prompts/02-seed-data.md`: a shared payload-hash helper with defined normalisation, HasData for the reference data and the six ACC-002 versions, a new SeedData migration, and SQL verification.
**What I did with it:** 
**Why:** 

## 047 · 2026-12-03 11:43 · Claude Code · Seed data
**Prompt:** "Follow the instructions in docs/prompts/02-seed-data.md"
**What it produced:** `TradePayloadHash` in Domain, `PortfolioSeed` in Infrastructure with `HasData` wired into the entity configurations, and the `SeedData` migration, applied to Docker. SQL checks: 2 accounts, 2 instruments, 5 prices, 6 trade versions, 0 IngestionLog rows; both TRX-2002 versions present; 5 latest versions for ACC-002; stored hashes match SHA-256 computed by SQL Server. Build had 0 warnings and 0 errors (no tests in the project yet).
**What I did with it:** 
**Why:** 

## 048 · 2026-12-03 11:53 · Claude chat · Review of seed data
**Prompt:** "All committed, please review."
**What it produced:** A review of commit 31788e6 against `docs/SEED_DATA.md`. Every seeded value matches the spec. The hash helper follows the agreed normalisation and Claude Code cross-checked it against SQL Server's own SHA-256, the migration's Down order respects the foreign keys, and the commit message is descriptive. Two minor points: AccountId is hashed "as given", but SQL Server's case-insensitive collation would accept `acc-001`, so ingestion should hash the account's stored ID; and explicit seeded identity values are safe because SQL Server moves the identity on to 7. It also renumbered this log again (entries 039–040 had clashed) and ticked build step 4.
**What I did with it:** 
**Why:** 

## 049 · 2026-12-03 11:57 · Claude chat · Task 2 decisions (part 1)
**Prompt:** "A stored Procedure. Full Precision"
**What it produced:** Recorded both decisions in a new Task 2 section of `docs/PLAN.md`. It raised three more points: the result shape (two result sets recommended), keeping the SQL as a readable `.sql` file deployed by a migration, and a correctness trap. The latest version per ExternalRef must be chosen *before* filtering by account and trade date, because a correction can change either; filtering first would let an outdated version show up in the snapshot. It suggested optionally adding a seed trade whose correction changes the trade date, to prove this.
**What I did with it:** 
**Why:** 

## 050 · 2026-12-03 11:57 · Claude chat · Task 2: one result set
**Prompt:** "One result set"
**What it produced:** Recorded the decision in `docs/PLAN.md`. It set out two ways to put the account summary in a single result set: a total row marked with a `RowType` column (via GROUPING SETS, which still returns a total row for an account with no positions), or account totals repeated as extra columns on every instrument row (via SUM() OVER (), which returns nothing for an empty account). It recommended the total row.
**What I did with it:** 
**Why:** 

## 051 · 2026-12-03 12:06 · Claude chat · Task 2 design and trade-date correction seed
**Prompt:** "Option 1, please add the trade-date correction to the seed data."
**What it produced:** Added TRX-2006 to `docs/SEED_DATA.md`: v1 traded 2 March, and a correction (v2, known 4 March) moves the trade date to 6 March. Results A and B are unchanged because v2 is excluded; result C was recalculated (AAPL 190 @ 183.684211; total 44,100.00, P/L 1,300.00); and a "filter-order check" records what a wrong implementation would show (AAPL 170 in A, 200 in B). Recorded the Task 2 decisions in `docs/PLAN.md` (one result set with a GROUPING SETS total row, a .sql source file deployed by migration, latest version chosen before filtering). Wrote `docs/prompts/03-task2-stored-procedure.md`: the seed addition, the procedure spec, an index proposal that must be shown to me before it is created, and verification of five cases against the expected results.
**What I did with it:** 
**Why:** 

## 052 · 2026-12-03 12:13 · Claude Code · Task 2: seed addition, procedure source and index proposal
**Prompt:** "Follow the instructions in docs/prompts/03-task2-stored-procedure.md"
**What it produced:** Added TRX-2006 with migration `SeedTradeDateCorrection` (applied to Docker) and wrote `db/StoredProcedures/usp_GetPortfolioSnapshot.sql`. Testing in a scratch database showed `GROUPING SETS` returns no total row for empty input, fixed with a one-row anchor. Proposed two index changes, measured on 125,008 synthetic versions: TradeVersions logical reads fell from 378,932 to 1,515. Stopped for approval before creating the procedure migration.
**What I did with it:** 
**Why:** 

## 053 · 2026-12-03 12:15 · Claude chat · Second opinion on Task 2 indexes
**Prompt:** Pasted Claude Code's proposed index DDL: a new (AccountId, ExternalRef, AsOf) index replacing IX_TradeVersions_AccountId, and the unique (ExternalRef, AsOf) index recreated with INCLUDE (AccountId, InstrumentId, Side, Quantity, Price, TradeDate).
**What it produced:** It agreed with both indexes. Index 1 covers step 1 (an AccountId seek, distinct ExternalRefs already in order) and still supports the account foreign key. Index 2 lets ranking seek per ExternalRef in AsOf order with no sort and no key lookups, and ingestion's "latest version" lookup will use it too. Two adjustments: define the indexes in the EF configuration (HasIndex + IncludeProperties) so the model snapshot doesn't drift; and note that drop-then-create briefly removes the uniqueness guarantee, so production would use CREATE ... WITH (DROP_EXISTING = ON, ONLINE = ON). It also noted the trade-off of extra storage and writes, which is acceptable for append-only, read-heavy data.
**What I did with it:** 
**Why:** 

## 054 · 2026-12-03 12:20 · Claude Code · Task 2: indexes, procedure migration and verification
**Prompt:** "Approved. Define both indexes in TradeVersionConfiguration (HasIndex + IncludeProperties) so the EF snapshot matches, and in the migration rebuild the unique index with CREATE ... WITH (DROP_EXISTING = ON) instead of DROP + CREATE if you can do that cleanly. Then continue."
**What it produced:** Both indexes in the EF configuration; migration `AddPortfolioSnapshotProcedure` (hand-edited for `DROP_EXISTING`, procedure SQL copied from the `.sql` file). Tested up, down, up and the idempotent script in scratch databases, then applied to Docker. All five cases match `docs/SEED_DATA.md` and TRX-2006 is excluded in A and B. Build had 0 warnings and 0 errors (no tests in the project yet). Recorded the indexes in `docs/PLAN.md`.
**What I did with it:** 
**Why:** 

## 055 · 2026-12-03 15:11 · Claude chat · Feature flag explained
**Prompt:** "Decisions 1 Please elaborate." (the feature flag for duplicate/correction handling)
**What it produced:** It explained that duplicate protection (the unique index and re-send detection) is a safety guarantee that should never be switched off; the flag should only control the new risky behaviour, applying corrections. It compared what "off" could mean: legacy apply-everything (impossible with the unique index), corrections held (accepted for audit but not applied), and shadow mode (log what would happen). It also compared Microsoft.FeatureManagement with IOptionsMonitor, covered per-account targeting for gradual rollout, and logging the flag state. Recommendation: Microsoft.FeatureManagement, "off" = corrections held and logged, plus targeting if time allows.
**What I did with it:** 
**Why:** 

## 056 · 2026-12-03 15:15 · Claude chat · Feature flag decided
**Prompt:** "Decisions 1. B 2. Microsoft.FeatureManagement 3. Note it"
**What it produced:** Recorded in `docs/PLAN.md`: Microsoft.FeatureManagement with a `TradeCorrections` flag. When it is off, corrections are held (logged with payload as Ignored, "Corrections disabled", 200 OK, and replayable). Duplicate protection is never flagged. The flag state is logged at startup and held corrections log what would have changed. Per-account targeting and a replay endpoint are noted as next steps for SOLUTION.md. The technology table now shows the feature flag as Decided.
**What I did with it:** 
**Why:** 

## 057 · 2026-12-03 15:16 · Claude chat · Oversell decision
**Prompt:** "2. Accept it because it is not the job of this application, and log it."
**What it produced:** Recorded in `docs/PLAN.md`: a SELL larger than the holding is accepted with a logged warning, and the position can go negative in the snapshot. Added an Assumptions entry for SOLUTION.md explaining why (the administration system is the system of record, and a correction that reduces an earlier BUY could cause a negative position anyway). It pointed out that the snapshot procedure currently omits only zero positions, so negative positions already show.
**What I did with it:** 
**Why:** 

## 058 · 2026-12-03 15:18 · Claude chat · Times without a time zone
**Prompt:** "For the purposes of this assessment, assume it to be UTC."
**What it produced:** Recorded in `docs/PLAN.md` as an assessment assumption (production would reject with 400); times with an offset are converted to UTC. It flagged an implementation trap: System.Text.Json parses a DateTimeOffset with no offset using the server's local offset (+02:00), which would shift times by two hours. So `as_of` should be bound as DateTime and normalised explicitly. All decisions needed for ingestion are now made.
**What I did with it:** 
**Why:** 

## 059 · 2026-12-03 15:19 · Claude chat · API design draft
**Prompt:** "Yes please" (to drafting the API surface before the ingestion prompt)
**What it produced:** `docs/API_DESIGN.md` (draft). It covers conventions (/api/v1, snake_case, ProblemDetails, correlation ID), POST /api/v1/trades with the full outcome/HTTP table including the flag-off and race-condition handling, GET snapshot calling the stored procedure with a rounded response shape, a GET trade audit-trail endpoint, /health, which project each part goes in, and the Serilog logging plan. Eight decisions (D1–D8), each with a recommendation.
**What I did with it:** 
**Why:** 

## 060 · 2026-12-03 15:22 · Claude chat · API design agreed; ingestion and snapshot prompts
**Prompt:** "all as recommended."
**What it produced:** Marked `docs/API_DESIGN.md` as agreed (D1–D8 as recommended) and updated build steps 7–8 in `docs/PLAN.md`. Wrote two Claude Code prompts. `docs/prompts/04-ingestion.md` covers cross-cutting setup, the Domain classifier with an explicit check order (a re-send of v1 after v2 is a Duplicate, not Stale), traps to avoid (raw body, DateTime normalisation, hashing stored IDs, held-correction and oversell warnings), and 13 verification cases, run on a scratch or reset database so ACC-001 stays empty. `docs/prompts/05-snapshot-and-audit.md` covers the stored-procedure reader, rounding rules, the audit endpoint, and verification against SEED_DATA results A/B/C.
**What I did with it:** 
**Why:** 

## 061 · 2026-12-03 15:35 · Claude Code · Task 1: trade ingestion API
**Prompt:** "Follow the instructions in docs/prompts/04-ingestion.md". It asked three questions the spec didn't cover, and I chose the recommended answer for each: reject quantity/price that don't fit decimal(19,6) with 400; return the matched version's `trade_version_id` for Duplicate and Conflict (null for Ignored); replace an unusable `X-Correlation-Id` with a generated one.
**What it produced:** `POST /api/v1/trades` and `/health`: `TradeVersionClassifier` (Domain), `TradeIngestionService` (Application), EF store (Infrastructure), controller, request parser, correlation-ID middleware, Serilog, ProblemDetails and the `TradeCorrections` flag (Api); the three answers recorded in `docs/API_DESIGN.md`. Verified the 13 cases and extras on a scratch database (then dropped); the concurrent requests exercised the unique-index path. Build had 0 warnings and 0 errors; there are no automated tests yet.
**What I did with it:** 
**Why:** 

## 062 · 2026-12-03 15:37 · Claude chat · Review of ingestion
**Prompt:** Shared Claude Code's ingestion results (13 verification cases plus extras, log samples, choices, and a concurrency limitation it found by reading the code).
**What it produced:** A review: all 13 cases pass, including real concurrency (10 identical requests gave 1 Accepted and 9 Duplicate, through the unique-index path). The classifier is a clean pure function with the agreed check order, and the store keeps one transaction with a 2601/2627 backstop. It recommended committing straight away (the work was still uncommitted). It assessed the limitation: with different as_of values in parallel, the final latest version is still right, but an extra version can be stored, and with the flag off a correction can slip past it. That undermines the "safe rollout" guarantee, so it recommended fixing it with a per-reference `sp_getapplock` in the transaction, and wrote `docs/prompts/04b-serialise-per-trade.md`. It also noted that Claude Code had stopped Docker Desktop.
**What I did with it:** 
**Why:** 

## 063 · 2026-12-03 15:52 · Claude Code · Serialise ingestion per trade reference
**Prompt:** "Yes, start 04b" (`docs/prompts/04b-serialise-per-trade.md`). It asked what a lock timeout should leave in IngestionLog, which the spec didn't cover, and I chose a `Rejected` row with a reason, keeping "every message is logged" without a migration.
**What it produced:** Read, classify and write now run in one transaction holding `sp_getapplock` per external_ref (`ITradeStore.RunExclusivelyAsync`); 503 after 5 seconds; outcome logs moved to after the commit; the 2601/2627 backstop kept; 503 request summaries logged as Warning. On a scratch database (then dropped), the previous commit stored all 10 simultaneous different-as_of messages, even with the flag off; with the fix, nothing was stored out of order, flag off stored one version per new reference, the 13 cases still passed, and the timeout and backstop were exercised. Build had 0 warnings and 0 errors; there are no automated tests yet.
**What I did with it:** 
**Why:** 

## 064 · 2026-12-03 15:58 · Claude Code · Task 1: snapshot and audit endpoints
**Prompt:** "Follow the instructions in docs/prompts/05-snapshot-and-audit.md". It asked whether audit log entries should include the raw payload, which the design didn't say, and I chose to include it.
**What it produced:** `GET /api/v1/accounts/{accountId}/snapshot` (calls `usp_GetPortfolioSnapshot`, rounds only in the response) and `GET /api/v1/trades/{externalRef}`. On a scratch database (then dropped), SEED_DATA snapshots A, B and C and the ACC-001 demo matched on every value, and the earlier trade-message cases still passed. It found that a very large position makes the snapshot fail with a SQL arithmetic overflow (500), and that totals don't reconcile for a position with only SELLs; neither was changed. Build had 0 warnings and 0 errors; there are no automated tests yet.
**What I did with it:** 
**Why:** 

## 065 · 2026-12-03 16:04 · Claude chat · Review of the race fix and the snapshot/audit endpoints
**Prompt:** "All Done."
**What it produced:** Reviewed commits 3d379a2 (per-reference sp_getapplock: proven on the before/after race tests, timeout returns 503 and is logged, backstop kept, API_DESIGN updated) and 6e368c8 (snapshot and audit endpoints: A, B, C and ACC-001 match exactly). It assessed the two issues Claude Code reported. First, an arithmetic overflow for huge positions: the procedure's decimal(28,12) results hold about 16 integer digits, so a single position worth over ~10^15 USD overflows. That is unreachable in practice, so document the limit (or widen to decimal(38,12)). Second, totals don't reconcile for a SELL-only (short) position: there is no BUY, so unit cost and cost are null while market value is counted. This follows from the oversell decision, so document what each total covers. Next step: the end-to-end test (build step 9).
**What I did with it:** 
**Why:** 

## 066 · 2026-12-03 16:05 · Claude chat · Document the two limits; end-to-end test prompt
**Prompt:** "yes please" (to documenting both reported issues and writing the test prompt)
**What it produced:** Added two Assumptions to `docs/PLAN.md` (the value-range limit of decimal(28,12), and SELL-only positions having no cost basis, so totals don't reconcile). Wrote `docs/prompts/06-end-to-end-test.md`: WebApplicationFactory + a Testcontainers SQL Server running the real migrations, plain xUnit asserts (avoiding FluentAssertions' commercial licence), and one test covering submit, duplicate, correction, the snapshot now, the snapshot known before the correction (120 shares, P/L 72.00), and the audit trail. It also asks Claude Code to prove the test can fail by temporarily breaking the classifier, and to document how to run the test in the README.
**What I did with it:** 
**Why:** 

## 067 · 2026-12-03 16:11 · Claude Code · The end-to-end test
**Prompt:** "Follow the instructions in docs/prompts/06-end-to-end-test.md"
**What it produced:** One end-to-end test (`ApiFixture` + `EndToEndTests`): WebApplicationFactory in a "Testing" environment against a Testcontainers SQL Server with the real migrations; test packages updated (xunit stays on 2.9.3, which NuGet now marks legacy in favour of xunit.v3); README section on running it. It passed (22-35 s wall clock including the build). With the classifier temporarily treating a Duplicate as a Correction it failed at step 2 (500, because the unique index refused the second version); reverted and green again.
**What I did with it:** 
**Why:** 

## 068 · 2026-12-03 16:15 · Claude chat · Review of the end-to-end test
**Prompt:** "Done."
**What it produced:** A review of commit e05f0fe. The test reads as the brief's story, with step comments, exact decimal asserts and the response body in the failure message. It runs against a real SQL Server with the real migrations, and was proven to fail when the classifier was broken. It pointed out that the deliberate break showed defence in depth: even with the classifier wrong, the unique index refused to store the duplicate (500 rather than a double-applied trade). It noted that xunit 2.9.3 is now marked legacy in favour of xunit.v3 (fine to keep; mention it). Remaining: the .http demo, SOLUTION.md, a README check, the AI_USAGE reasoning, and the video.
**What I did with it:** 
**Why:** 

## 069 · 2026-12-03 16:16 · Claude chat · .http demo prompt
**Prompt:** "Yes" (to writing the .http demo prompt)
**What it produced:** `docs/prompts/07-http-demo.md`: a `Portfolio.Api.http` file in the Api project (visible in Visual Studio) with 12 numbered requests in story order (health, accept, duplicate, correction, snapshot, snapshot known before the correction, conflict, stale, 422, 400, audit trail, ACC-002 snapshots A/B/C). Each has its expected result in a comment and a demo correlation ID. It also includes a written flag-off demo, a documented reset to the seeded state so the demo can be repeated, and verification of every request.
**What I did with it:** 
**Why:** 

## 070 · 2026-12-03 16:20 · Claude Code · The .http demo file
**Prompt:** "Follow the instructions in docs/prompts/07-http-demo.md"
**What it produced:** `src/Portfolio.Api/Portfolio.Api.http` (14 requests with expected results, plus the flag-off steps), a "Demo" section in README.md, reset by `dotnet ef database drop --force` then `database update`. A script that reads the .http file ran every request against a reset database and all matched, including the flag-off steps; the database was then reset again. "Send request" in Visual Studio itself was not tried.
**What I did with it:** 
**Why:** 

## 071 · 2026-12-03 16:30 · Claude chat · Documentation clean-up and SOLUTION.md draft
**Prompt:** "Can we clean up the .md files? They are verbose and might be hard to read." (Then chose "Restructure": move decisions into a SOLUTION.md draft and slim the rest. The question about the log was left unanswered, so Claude left the entries and prompts unchanged.)
**What it produced:** A first-draft `SOLUTION.md` assembled from my recorded decisions: approach, architecture, data model, ingestion rules, feature flag, snapshot rules, performance at volume (indexes, SARGability, partitioning/archival), operability, testing, security, an assumptions table, and .NET Framework 4.8 vs .NET 8. `docs/PLAN.md` cut from about 3,200 to about 400 words (approach, progress, open items, deliverables). `API_DESIGN.md` reduced to the API contract; `SEED_DATA.md` tightened; the worked examples moved into `GLOSSARY.md`. `README.md` restructured with a document map; `CLAUDE.md` updated to the current state. Added an "At a glance" index to this log; the entries and prompt files are unchanged. New open item: confirm "no authentication" or add an API key.
**What I did with it:** 
**Why:** 

## 072 · 2026-12-03 16:36 · Claude chat · Authentication decided
**Prompt:** "authentication - leave as is."
**What it produced:** Closed the open item in `docs/PLAN.md`: no authentication in the code, so reviewers can run it with no setup; the production approach (OAuth2 client credentials, scopes, protecting the audit endpoint) stays documented in SOLUTION.md §10.
**What I did with it:** 
**Why:** 

## 073 · 2026-12-03 16:45 · Claude chat · Prompt files: index and headers
**Prompt:** "Can we clean up the prompts .md files." Claude advised against rewording them, because the assessment asks for the prompts actually used, and suggested an index and per-file headers instead. I answered "both please".
**What it produced:** `docs/prompts/README.md`, an index of the eight prompts (purpose and result) that explains they are kept word for word. Each prompt file got a short header table (when it was used, the chat and Claude Code entries, purpose, result) above a line marking the original. It checked against Git that every original prompt text is byte-for-byte unchanged.
**What I did with it:** 
**Why:** 

## 074 · 2026-12-04 09:34 · Claude Code · Rejecting a known_at earlier than the snapshot date
**Prompt:** "In the snapshot endpoint, return 400 (ProblemDetails, "known_at cannot be earlier than the snapshot date.") when known_at is given and is earlier than the start of date (00:00 UTC). Update docs/API_DESIGN.md (section 2) and the .http file if needed, verify with a request before and after the rule, run the test, add an AI_USAGE.md entry (read the last number first), and suggest a commit message."
**What it produced:** The check in `AccountsController`, the rule in `docs/API_DESIGN.md` §2 (its example URL would now be rejected, so it was changed), demo request 12d and the Swagger description. Against the local database, early `known_at` requests returned 200 before and 400 after, exactly 00:00 stayed 200; build had 0 warnings and 0 errors and the end-to-end test passed (it does not cover the new rule).
**What I did with it:** 
**Why:** 

## 075 · 2026-12-04 09:57 · Claude Code · Noting the known_at rule in SOLUTION.md
**Prompt:** "Yes, add the line" (to adding a line to SOLUTION.md section 6 saying the API rejects an earlier `known_at` but the stored procedure doesn't)
**What it produced:** One bullet under "Two time parameters" in `SOLUTION.md` §6. Documentation only, so nothing was rebuilt or retested.
**What I did with it:** 
**Why:** 

## 076 · 2026-12-04 10:06 · Claude chat · README note on dates and times
**Prompt:** "Does my readme doc specify that the dates must be entered in UTC format?", then "please" (to adding a note).
**What it produced:** Confirmed the README didn't mention it (the rules were only in docs/API_DESIGN.md) and that UTC isn't strictly required (offsets are converted; no zone is treated as UTC). Added a short "Dates and times" section to README.md.
**What I did with it:** 
**Why:** 

## 077 · 2026-12-04 10:07 · Claude chat · README for the stored procedure
**Prompt:** "could we have a separate readme doc for the stored procedure as it can be run as a stand alone?"
**What it produced:** `db/StoredProcedures/README.md`: what the procedure does, prerequisites and manual deployment, connection settings (including sqlcmd inside the container), parameters (with the business-time vs system-time distinction), example EXEC calls with expected totals for results A/B/C and the empty cases, the result columns for INSTRUMENT and ACCOUNT rows, and notes (full precision, KnownAt is UTC with no conversion, the API's known_at rule doesn't apply here). Linked from README.md and SOLUTION.md.
**What I did with it:** 
**Why:** 

## 078 · 2026-12-04 10:20 · Claude chat · Decision change: block account/instrument changes
**Prompt:** "I would very much like to block it. I didn't understand the implications at the time. This will mean a change to the stored procedure and the code as well as an explanation in the documentation."
**What it produced:** Wrote `docs/prompts/08-block-account-instrument-changes.md`. A correction with a later as_of that changes the account or instrument becomes Rejected (422, logged, nothing stored), checked before the feature flag and using stored canonical IDs, so a letter-case difference still counts as the same account. It recommended **not** changing the stored procedure's logic: "latest version first, then filter" gives the same results when moves are rejected and stays correct for data written another way. Only its header comment is reworded. Docs to update: API_DESIGN, SOLUTION §4/§6/§11 and the procedure README. Six verification cases plus the test.
**What I did with it:** 
**Why:** 

## 079 · 2026-12-04 10:24 · Claude chat · Simplify the stored procedure too
**Prompt:** "I would like the stored procedure to change. I am trying to simplify the stored procedure so that I can explain it. We can put an assumption in the readme to explain that we have assumed there will be no cases where the trade would be moved to another account rather than cancelled and redone."
**What it produced:** Updated prompt 08 before it was run (I chose simplicity over Claude's defensive-procedure recommendation). The `AccountRefs` CTE is removed and `RankedVersions` reads only the account's own versions, while "latest version first, then filter by trade date" stays for trade-date corrections. The account index becomes the covering index and the unique index goes back to plain. Claude Code must re-measure reads, show the DDL for approval, and prove identical results for A, B, C and the empty cases. The assumption goes in the procedure README and SOLUTION §11.
**What I did with it:** 
**Why:** 

## 080 · 2026-12-04 10:33 · Claude Code · Block account/instrument changes; simpler procedure proposed
**Prompt:** "Follow the instructions in `docs/prompts/08-block-account-instrument-changes.md`" (passed on by another Claude Code session)
**What it produced:** Ingestion now rejects (422, logged, nothing stored) a later correction that changes the account or instrument, flag on or off, with API_DESIGN and SOLUTION §2/§4/§11 updated; cases 1–6 passed on a scratch database and the test passes. Rewrote the procedure source without `AccountRefs` and proposed the two index changes: on 125,008 synthetic versions TradeVersions logical reads fell from 1,510 to 9, with identical results. Noted that the prompted index key still leaves a sort (`AsOf DESC` removes it), and stopped for approval before the procedure migration.
**What I did with it:** 
**Why:** 

## 081 · 2026-12-04 10:41 · Claude Code · Simpler procedure and indexes: migration and verification
**Prompt:** "Approve with DESC"
**What it produced:** EF index configuration and migration `SimplifyPortfolioSnapshotProcedure` (hand-edited for `DROP_EXISTING`; `Down` restores the previous procedure and indexes), tested up, down, up and as an idempotent script, then applied to Docker; SOLUTION §6/§7/§11 and the procedure README (Assumptions) updated. On 125,008 synthetic versions TradeVersions logical reads went from 1,510 to 9 with no sort; A, B, C and the empty cases are identical to the old procedure and match SEED_DATA (TRX-2006 excluded); cases 1–6 rerun and `dotnet test` passes.
**What I did with it:** 
**Why:** 

## 082 · 2026-12-04 10:52 · Claude Code · Clean-clone check from the README
**Prompt:** "Do a clean clone check following only the README"
**What it produced:** Cloned the public repo (c5a156e) without credentials, with an empty NuGet cache and tool folder and a new database volume: README steps 1–5, every request in the `.http` demo including the flag-off step (replayed by script, twice, with the reset commands between), data kept across `docker compose down`, and `dotnet test` all worked. Not covered: Visual Studio's "Send request" and a first-time image download. The README doesn't say ports 1433 and 5260 must be free. Ticked the item in PLAN.md.
**What I did with it:** 
**Why:** 

## 083 · 2026-12-04 10:55 · Claude Code · README note on ports
**Prompt:** "Add the note"
**What it produced:** One bullet under Prerequisites in `README.md`: ports 1433 and 5260 must be free (stop anything else on 1433, such as a local SQL Server); `dotnet test` needs neither. Documentation only, so nothing was rebuilt or retested.
**What I did with it:** 
**Why:** 

## 084 · 2026-12-04 10:59 · Claude chat · Validation in the stored procedure
**Prompt:** "There is no error handling or validation in the stored procedure. Can we add some?"
**What it produced:** `docs/prompts/09-procedure-validation.md`: four input checks at the start of the procedure using THROW 50001–50004 (missing account ID, missing date, unknown account, which today silently returns a zero total, and KnownAt earlier than AsOfDate, matching the API rule). There is deliberately no TRY/CATCH, so unexpected errors reach the caller unchanged. The API's behaviour is unchanged because it checks first. Deployed by a new migration; Errors section in the procedure README; verification of each error and of unchanged results.
**What I did with it:** 
**Why:** 

## 085 · 2026-12-04 11:05 · Claude Code · Input validation in the stored procedure
**Prompt:** "Follow the instructions in docs/prompts/09-procedure-validation.md"
**What it produced:** Four `IF ... THROW` checks (50001–50004) at the start of `usp_GetPortfolioSnapshot`, deployed by migration `ValidateSnapshotProcedureInputs` (applied to Docker); header "Validation" section, Errors table in the procedure README, SOLUTION §6. On a scratch database: each error raised with its number and message when called with sqlcmd, A, B, C and the empty cases unchanged, API responses identical under the old and new procedure (a blank account in the URL is, as before, a 400 from ASP.NET), an overflow still arrives as SQL Server's error 8115; `dotnet test` passes.
**What I did with it:** 
**Why:** 

## 086 · 2026-12-04 11:11 · Claude chat · Date and time rules in the READMEs
**Prompt:** "Could we add these points to the Readme docs?" (after asking whether a date-only datetime defaults to midnight, and whether a time would be ignored)
**What it produced:** The README's "Dates and times" section became a small table (date-only fields reject a time; timestamps need a T, Z/offset/no-zone rules, %2B for + in URLs, a bare date rejected) plus a note on known_at (optional; end-of-day example; not earlier than date). The procedure README gained "Dates and times when calling the procedure directly": KnownAt must be UTC; a date-only KnownAt means midnight at the start of the day; a time on AsOfDate is silently dropped; use language-independent formats.
**What I did with it:** 
**Why:** 

## 087 · 2026-12-04 11:32 · Claude chat · Simplifying SOLUTION.md
**Prompt:** "Even I can't be bothered to read through the whole solution.md. Is there a way to uncomplicate it?"
**What it produced:** Rewrote `SOLUTION.md` from about 2,640 to about 1,840 words in plainer language. A new "In short" section gives the whole design in seven bullets. Details that already live elsewhere are linked rather than repeated (API_DESIGN, the procedure README). Logging, errors and testing are merged into one section, and the assumptions and .NET 4.8 tables are trimmed. Everything the brief requires is still covered (precision, cost basis, the flag, valuation rules, indexes, SARGability, partitioning/archiving, .NET 4.8). My own Approach paragraph is kept, with only three typos fixed.
**What I did with it:** 
**Why:** 
