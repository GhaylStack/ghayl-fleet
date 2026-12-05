# Development

Use the SDK pinned by global.json, Node.js accepted by both client manifests, and the checked-in npm locks. Fleet is an application generated from GhaylStack. It does not ship a Fleet CLI or project-template package.

## Local application

```sh
npm ci --prefix clients/admin
npm ci --prefix clients/dashboard
dotnet restore src/GhaylFleet.slnx
dotnet build src/GhaylFleet.slnx -c Release --no-restore
dotnet run --project src/Host/GhaylFleet.AppHost --launch-profile https
```

Aspire requires Docker and runs the migrator before the API. Read allocated endpoints in Aspire. Standalone web development uses ports 5173 and 5174. Trust the local ASP.NET certificate where supported; keep development credentials out of production.

For a native PostgreSQL development instance, supply DatabaseOptions__ConnectionString and run the explicit migrator before the API:

```sh
dotnet run --project src/Host/GhaylFleet.DbMigrator -- apply --seed
dotnet run --project src/Host/GhaylFleet.Api
```

Use DOTNET_ENVIRONMENT=Development only for isolated development. Production requires real secrets and service origins. New Fleet workspaces are empty; inherited seed-demo data is for platform demos.

## Validation

```sh
npm run lint --prefix clients/admin
npm run build --prefix clients/admin
npm run lint --prefix clients/dashboard
npm run build --prefix clients/dashboard
dotnet test src/Tests/Fleet.Tests -c Release
```

Install matching Chromium using `npx playwright install --with-deps chromium` in each client before `npm run test:e2e`. Browser suites include intercepted API tests; supplement them with real database/API acceptance.

When Docker is unavailable, scripts/with-postgres.py runs a command against a fresh native PostgreSQL cluster. Set FLEET_POSTGRES_BIN to its binary directory:

```sh
python3 scripts/with-postgres.py -- dotnet test src/Tests/Fleet.Tests -c Release
```

It generates temporary credentials, exports FLEET_TEST_CONNECTION and DatabaseOptions__ConnectionString, and removes its own database afterward. The inherited integration suites use Testcontainers and need Docker; PDF tests also need the pinned sandboxed Chromium.

## Engineering boundaries

Fleet lives in src/Modules/Fleet. Reuse identity, tenants, organizational scope, files, audit and permissions through contracts. Never accept tenant identifiers from request bodies or disable isolation in personal mode. Enforce scheduling, inventory and maintenance rules on the server under concurrent requests.

Keep C# DTOs, API-CONTRACT.md, Dashboard and translations aligned. UI success means a completed server operation. Keep canonical units in persistence and convert at presentation boundaries.

Add migrations under src/Host/GhaylFleet.Migrations.PostgreSQL/Fleet. Test fresh migration and upgrade behavior. Do not substitute EnsureCreated.

Use synthetic records. Keep secrets, tokens, local databases, reports and build output out of git. Preserve licenses. Publication requires the owner's explicit authorization.
