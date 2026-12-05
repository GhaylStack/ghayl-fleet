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
| Maintenance | Inspections, linked defects, work orders, and recurring preventive rules by date, distance or engine hours; background scans create one active order per rule and completion advances its next cycle |
| Warranties | Vehicle and component coverage with date/odometer limits, expiry warnings and revision-checked updates |
| Recorded costs | Liquid fuel, completed maintenance and seven expense categories, with vehicle totals and cost per recorded kilometre; parts and stock movements remain linked to their work orders |
| Daily operations | Attention queue, contextual actions, CSV column mapping and preview before atomic import, reusable mappings in this browser, and scoped exports |
| Workspace | Guided personal/team/organization setup, Arabic/English, RTL/LTR, light/dark and responsive layouts |

The server enforces tenant boundaries, operation permissions, organizational scope, record revisions and concurrent booking/stock safeguards. The application reuses GhaylStack's identity and platform foundations. [Scope and limits](KNOWN-LIMITATIONS.md) distinguish these workflows from optional AI, telematics, native mobile and EV charging integrations.

## Design principles

- Personal, team and organization profiles share the same product.
- Separate technical readiness, schedule availability, ownership and temporary assignment.
- Reuse the GhaylStack identity, permission, audit, notification, file and interface foundations.
- Keep everyday operations available without an AI service.
- Show clear errors, traceable records and real results.

## Run the downloaded application

Install and start Docker Desktop (Linux containers), or Docker Engine with the Compose plugin. Download the complete ZIP from this private repository and extract it. **On Windows**, use one command from the extracted top-level folder:

```cmd
run-local.cmd
```

Or use `powershell -NoProfile -File run-local.ps1` in PowerShell. The Windows launcher discovers common Docker Desktop install locations when its CLI is missing from the current PATH, checks the Linux Docker daemon, creates or validates the private `.env`, builds and starts the Compose services, and displays the configured local URLs. Reuse built images with `run-local.cmd -NoBuild`. The launcher refuses non-loopback HTTP configuration; use the operations guide for a remote/production deployment. It never deletes existing data or replaces the saved credentials.

**On Linux/macOS**, run from the extracted top-level folder:

```sh
sh deploy/docker/setup.sh --non-interactive
cd deploy/docker
docker compose up -d --build
```

Both paths build the application inside Docker; no host .NET SDK or Node.js installation is required. The first build downloads dependencies and can take several minutes. Check `docker compose ps -a` and the API readiness endpoint before signing in.

Open [Admin](http://localhost:8081), sign in to tenant `root` as `admin@root.com` using the generated `SEED_ADMIN_PASSWORD` in your private `deploy/docker/.env`, and create your first workspace. Then open [Dashboard](http://localhost:8082) with that workspace's identifier and administrator. Setup preserves an existing `.env` and never deletes data. Read the [Arabic/English first-run guide](docs/FIRST-RUN.md) for the complete sequence and troubleshooting.

## Develop the application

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
