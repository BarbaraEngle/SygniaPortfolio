# Trade Ingestion and Portfolio Snapshot Service

## Run locally

### Prerequisites
- .NET 8 SDK, version 8.0.422 or later in the 8.0 line (see `global.json`)
- Docker with Linux containers

### Steps
Run these from the repository root.

1. Start SQL Server and wait until it is healthy:

   ```
   docker compose up -d --wait
   ```

2. Restore the local tools (`dotnet-ef`):

   ```
   dotnet tool restore
   ```

3. Create the database and apply the migrations:

   ```
   dotnet ef database update --project src/Portfolio.Infrastructure --startup-project src/Portfolio.Api
   ```

4. Start the API:

   ```
   dotnet run --project src/Portfolio.Api --launch-profile http
   ```

5. Open Swagger at <http://localhost:5260/swagger>.

Press Ctrl+C to stop the API. `docker compose down` stops SQL Server and keeps the data; add `-v` to delete the data as well.

### Configuration
No setup is needed. The SQL Server password in `docker-compose.yml` and `appsettings.Development.json` is a throwaway value for local development only. `appsettings.json` contains no credentials.

To use a different SQL Server, set the `ConnectionStrings__Portfolio` environment variable.
