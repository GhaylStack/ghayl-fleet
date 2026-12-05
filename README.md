# Ghayl Fleet

**Fleet, maintenance and operations for individuals, teams and organizations.**

[العربية](README.ar.md) · [Foundation](UPSTREAM.md) · [Delivery status](docs/DELIVERY-STATUS.md) · [Roadmap](ROADMAP.md) · [Product page](site/README.md)

Ghayl Fleet is a new application built on GhaylStack. It brings vehicles, drivers, trips, inspections, maintenance, fuel and parts into one Arabic/English workspace, with configurable operating policies and tenant-scoped access.

**Private release candidate · 0.1.0-preview.** The application, product page and operating guides are implemented. Keep this repository private while the remaining release gates are completed. [Delivery status](docs/DELIVERY-STATUS.md) records the actual local and hosted evidence; deployment to a production environment is a separate acceptance step.

![Arabic Fleet dashboard with labelled synthetic records](docs/marketing/previews/overview-ar-dark-synthetic.png)

The screenshot shows the actual React interface with labelled synthetic API fixtures. It is a review image, not customer data or a live tracking service.

## Included workflows

| Area | Delivered behavior |
| --- | --- |
| Vehicles and people | Vehicle records, ownership, temporary assignments, drivers, expiry dates and authenticated QR shortcuts |
| Journeys | Configurable approval, scheduling, departure, completion and cancellation with conflict and readiness checks |
| Maintenance | Inspections, linked defect follow-up, work orders, and service thresholds by date, distance or engine hours |
| Running costs | Liquid-fuel records, parts and stock movements, and reports based on recorded costs and completed journeys |
| Daily operations | Attention queue, contextual actions, CSV validation before atomic import, and scoped exports |
| Workspace | Personal/team/organization settings, Arabic/English, RTL/LTR, light/dark and responsive layouts |

The server enforces tenant boundaries, operation permissions, organizational scope, record revisions and concurrent booking/stock safeguards. The application reuses GhaylStack's identity and platform foundations. [Scope and limits](KNOWN-LIMITATIONS.md) distinguish these workflows from optional AI, telematics, native mobile and EV charging integrations.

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

For a deployment, use the separate [operations guide](docs/OPERATIONS.md). It covers explicit migrations, environment configuration, backup, restore and upgrades. The [operator guide](docs/OPERATOR-GUIDE.md) explains everyday work; the [API contract](src/Modules/Fleet/API-CONTRACT.md) describes integrations.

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
