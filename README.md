# HealthPractiseSupportOffice API

A small ASP.NET Core 10 REST API starter for product management. The API project contains feature-focused HTTP, application, domain, and infrastructure code to keep this existing starter compact. Products endpoints depend on the EF Core context; the domain model is independent of HTTP. Integration tests live in a separate project and replace the production database/authentication only inside `WebApplicationFactory`.

## Requirements

- .NET 10 SDK
- Docker Desktop with Docker Compose (for local SQL Server)
- An OIDC provider (for example Microsoft Entra ID or Keycloak) configured to issue access tokens for this API

Trust the local HTTPS development certificate once per workstation with `dotnet dev-certs https --trust`.

## Start SQL Server

From the repository root:

```powershell
Copy-Item .env.example .env
# Edit .env and set a strong local SQL Server password
docker compose up -d sqlserver
```

Wait until `docker compose ps` reports SQL Server healthy. The sample connection string uses `localhost,1433`, database `StarterApi`, and SQL login `sa`.

## Configure secrets and OIDC

Set local-only values with .NET user secrets (run from `HealthPractiseSupportOffice`):

```powershell
cd HealthPractiseSupportOffice
dotnet user-secrets set "Database:ConnectionString" "Server=localhost,1433;Database=StarterApi;User Id=sa;Password=<your-.env-password>;Encrypt=True;TrustServerCertificate=True"
dotnet user-secrets set "Authentication:Oidc:Authority" "https://<your-issuer>/"
dotnet user-secrets set "Authentication:Oidc:Audience" "<your-api-audience>"
```

Alternatively, use environment variables such as `Database__ConnectionString`, `Authentication__Oidc__Authority`, and `Authentication__Oidc__Audience`. Configure the provider to publish OIDC discovery metadata and signing keys, and issue tokens with `products.read` and/or `products.write` in the configured `scope` claim. The API validates issuer, audience, signature, and expiration; token issuance, passwords, and refresh tokens remain with the identity provider. `Authentication:Oidc:ScopeClaimName` can be changed for providers that use a different scope claim. The API does not include any production authentication bypass.

## Apply migrations and run the API

Install the EF CLI if needed and apply the checked-in migration before starting the API:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
dotnet ef database update --project .\HealthPractiseSupportOffice.csproj
 dotnet run --launch-profile https
```

Run those commands from the `HealthPractiseSupportOffice` directory. For deployment, run `dotnet ef database update` as a controlled deployment/release step before rolling out the API; the application intentionally does not apply schema changes at startup. Set `ASPNETCORE_ENVIRONMENT=Production` in production and terminate TLS at the hosting platform or reverse proxy. When behind a proxy, configure only its trusted IP in `ReverseProxy:KnownProxies`; forwarded headers from other sources are ignored. The proxy must forward the original scheme so HTTPS redirects and secure transport behavior remain correct.

The API uses HSTS outside Development. CORS is disabled until explicit origins are configured under `Cors:AllowedOrigins`. Rate limiting uses an authenticated token subject, or the remote IP for anonymous requests; anonymous health endpoints are IP-limited. The in-memory fixed-window limiter is per application instance. Middleware order is forwarded headers, exception handling, HTTPS/security and request logging, routing/CORS, authentication, rate limiting, then authorization.

## Call the API

Swagger UI is available at `/swagger` in Development. Open [HealthPractiseSupportOffice.http](HealthPractiseSupportOffice/HealthPractiseSupportOffice.http) and set `AccessToken` to an access token from the configured identity provider. Example:

```http
GET https://localhost:7217/api/v1/products?page=1&pageSize=20&search=example
Authorization: Bearer <access-token>
```

`GET` operations require `products.read`; create, update, and delete require `products.write`. List results are ordered by product name and ID, with a maximum page size of 100. Duplicate SKUs return 409. Errors use RFC 9457 Problem Details with a trace ID. Request logging records method, path, status, duration, and trace ID only; it does not log authorization headers, tokens, bodies, or secrets.

Liveness (`/health/live`) reports process health. Readiness (`/health/ready`) checks database connectivity and returns only a status, never connection information or exception details. OpenTelemetry ASP.NET Core and outgoing HTTP instrumentation are enabled; OTLP export is opt-in via `OpenTelemetry:Otlp:Enabled` and `OpenTelemetry:Otlp:Endpoint`.

## Tests

```powershell
dotnet restore .\HealthPractiseSupportOffice.slnx
dotnet build .\HealthPractiseSupportOffice.slnx --configuration Release
dotnet test .\HealthPractiseSupportOffice.slnx --configuration Release
```

The WebApplicationFactory suite runs against an isolated in-memory SQLite database and a test-only authentication handler. The SQL Server unique-constraint test is explicitly skipped unless `SQLSERVER_TEST_CONNECTION_STRING` points to a dedicated disposable test database; it applies the real migration and verifies duplicate SKU rejection. Never point that variable at production or shared data. Run it with:

```powershell
$env:SQLSERVER_TEST_CONNECTION_STRING = "Server=localhost,1433;Database=StarterApiTests;User Id=sa;Password=<your-password>;Encrypt=True;TrustServerCertificate=True"
dotnet test .\HealthPractiseSupportOffice.IntegrationTests\HealthPractiseSupportOffice.IntegrationTests.csproj --configuration Release
```

The repo's GitHub Actions workflow restores, builds Release, and runs tests. Production migrations remain an explicit deployment step.
