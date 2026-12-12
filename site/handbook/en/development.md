# Develop with Aspire

Build the checked-out application and find the components behind a change.

## Prepare the source

Use the SDK in `global.json` (11.0.101, latest patch), Node.js compatible with both manifests (`^20.19.0 || >=22.13.0`), npm and Docker. Run from the source root.

```sh
npm ci --prefix clients/admin
npm ci --prefix clients/dashboard
dotnet restore src/GhaylFleet.slnx
dotnet build src/GhaylFleet.slnx -c Release --no-restore
dotnet run --project src/Host/GhaylFleet.AppHost --launch-profile https
```

Read the allocated endpoints in Aspire. Keep development accounts inside an isolated environment. Fleet ships as an application with source. The [Docker quick start](quickstart.md) runs it without a project generator.

## Trace a feature

Start in `clients/dashboard/src/pages/fleet`. Follow the request through `clients/dashboard/src/api` to `src/Modules/Fleet`. Update the contracts, API documentation and both locale catalogs together. Place explicit schema changes in `src/Host/GhaylFleet.Migrations.PostgreSQL/Fleet`.

## Check your change

Test one permitted operation, one denied scope and a conflicting revision. Run the [validation commands](testing.md).
