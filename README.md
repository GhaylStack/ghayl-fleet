# Ghayl Fleet

**Fleet, maintenance and operations for individuals, teams and organizations.**

[العربية](README.ar.md) · [Foundation](UPSTREAM.md) · [Delivery status](docs/DELIVERY-STATUS.md)

Ghayl Fleet is a new application built on GhaylStack. It brings vehicles, drivers, trips, inspections, maintenance, fuel and parts into one Arabic/English workspace, with configurable operating policies and tenant-scoped access.

**Private implementation and release acceptance are in progress.** This repository has not been declared ready for public production release. See the delivery status for verified results and remaining gates.

## Design principles

- Personal, team and organization profiles share the same product.
- Separate technical readiness, schedule availability, ownership and temporary assignment.
- Reuse the GhaylStack identity, permission, audit, notification, file and interface foundations.
- Keep everyday operations available without an AI service.
- Show clear errors, traceable records and real results.

## Getting started

The solution requires the SDK pinned in `global.json`, Node.js matching the client manifests, and PostgreSQL. The included Aspire environment orchestrates local services when Docker is available.

```sh
npm ci --prefix clients/admin
npm ci --prefix clients/dashboard
dotnet build src/GhaylFleet.slnx -c Release
dotnet run --project src/Host/GhaylFleet.AppHost --launch-profile https
```

Development demo accounts and credentials are only for isolated development. Configure production secrets and service origins through the deployment environment.

## Project layout

| Path | Responsibility |
| --- | --- |
| `src/Modules/Fleet` | Fleet business rules, persistence and API |
| `clients/dashboard` | Operational application |
| `clients/admin` | Tenant, identity and platform administration |
| `clients/mobile` | Inherited experimental mobile foundation |
| `site` | Private product page and launch materials |
| `docs` | Product, operations and acceptance documentation |

## License and credits

See [LICENSE](LICENSE), [NOTICE](NOTICE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Ghayl Fleet is based on the GhaylStack release recorded in [UPSTREAM.md](UPSTREAM.md).
