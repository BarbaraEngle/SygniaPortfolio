**01 · Connection string fix**

| | |
|---|---|
| Used | 2026-12-03, about 10:05 |
| Written in | Claude chat ([AI_USAGE_LOG.md](../AI_USAGE_LOG.md) entries 035–036) |
| Run by | Claude Code (entry 039) |
| Purpose | Make the project run straight after cloning: a committed dev-only SQL password instead of user secrets and a gitignored .env file. |
| Result | Dev password in docker-compose.yml and appsettings.Development.json, user secrets removed, Docker volume recreated; the API started with no secrets present. |

---
*Original prompt below, unchanged. References to sections of docs/PLAN.md describe that file as it was when the prompt was used.*

# Prompt: connection string fix

Re-read CLAUDE.md — the connection string decision changed. Update the setup so a reviewer can clone and run with no extra steps:

1. docker-compose.yml: use a fixed dev-only SA password `Dev_Passw0rd!` instead of requiring .env. Delete .env and .env.example.
2. appsettings.Development.json: add `ConnectionStrings:Portfolio` for localhost,1433 with that password and TrustServerCertificate=True. appsettings.json stays credential-free.
3. Remove `<UserSecretsId>` from Portfolio.Api.csproj, clear my local user secrets, and update the error message in DependencyInjection.cs to mention appsettings.Development.json / environment variable.
4. Recreate the database: `docker compose down -v`, `docker compose up -d`, then apply the migration again.
5. Verify the API starts with no user secrets or .env present.
