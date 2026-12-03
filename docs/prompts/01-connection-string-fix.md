# Prompt: connection string fix

Re-read CLAUDE.md — the connection string decision changed. Update the setup so a reviewer can clone and run with no extra steps:

1. docker-compose.yml: use a fixed dev-only SA password `Dev_Passw0rd!` instead of requiring .env. Delete .env and .env.example.
2. appsettings.Development.json: add `ConnectionStrings:Portfolio` for localhost,1433 with that password and TrustServerCertificate=True. appsettings.json stays credential-free.
3. Remove `<UserSecretsId>` from Portfolio.Api.csproj, clear my local user secrets, and update the error message in DependencyInjection.cs to mention appsettings.Development.json / environment variable.
4. Recreate the database: `docker compose down -v`, `docker compose up -d`, then apply the migration again.
5. Verify the API starts with no user secrets or .env present.
