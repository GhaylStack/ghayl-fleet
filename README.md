# Ghayl Fleet

**Fleet, maintenance and operations for individuals, teams and organizations.**

[العربية](README.ar.md) · [Quickstart](docs/FIRST-RUN.md) · [Source ZIP](START-HERE.md#source-zip) · [Product site preview](site/README.md) · [Delivery evidence](docs/DELIVERY-STATUS.md)

Ghayl Fleet brings vehicles, drivers, trips, inspections, maintenance, fuel and parts into one Arabic/English workspace, with configurable operating policies and tenant-scoped access. The web application and its services run on your own host.

**0.1.0-preview · private.** The release scope below is available in the preview source. Acceptance of the combined R3 candidate and its intended deployment is pending. The delivery record ties earlier installation, recovery and CI results to their tested revisions. [Delivery evidence](docs/DELIVERY-STATUS.md)

![Arabic Fleet dashboard during an earlier run against the API and PostgreSQL](docs/marketing/previews/real-overview-ar-desktop.png)

This earlier web acceptance run used synthetic workspace records saved through the API to a disposable PostgreSQL database. [Screenshot provenance](docs/marketing/previews/README.md)

## Included workflows

| Area | Delivered behavior |
| --- | --- |
| Vehicles and people | Vehicle records, ownership, temporary assignments, drivers, expiry dates and authenticated QR shortcuts |
| Journeys | Configurable approval, scheduling, departure, completion and cancellation with conflict and readiness checks |
| Maintenance | Inspections, linked defects, work orders and recurring preventive rules by date, distance or engine hours. When job infrastructure is running, a scan creates one active order per rule and completion advances its next cycle. |
| Warranties | Vehicle and component coverage with date/odometer limits, expiry warnings and revision-checked updates |
| Recorded costs | Liquid fuel, completed maintenance and seven expense categories, with vehicle totals and cost per recorded kilometre; parts and stock movements remain linked to their work orders |
| Daily operations | Attention queue, contextual actions, CSV column mapping and preview before atomic import, reusable mappings in this browser, and scoped exports |
| Workspace | Guided personal/team/organization setup, Arabic/English, RTL/LTR, light/dark and responsive layouts |

The server enforces tenant boundaries, operation permissions, organizational scope, record revisions and concurrent booking and stock safeguards. The application reuses GhaylStack’s identity and platform foundations.

The R3 targets include reviewed fuel-card reconciliation, EV charging records, native offline inspections, optional telemetry and routing, driver analytics and grounded AI assistance. These capabilities have separate acceptance gates. Core web workflows operate independently of those integrations. [Feature status](docs/marketing/feature-status.md) · [Scope and limits](KNOWN-LIMITATIONS.md) · [Roadmap](ROADMAP.md)

## Run the downloaded application

Obtain the complete source ZIP through authorized repository access and extract it. **On Windows**, start a local Docker Desktop engine in Linux-container mode, then run this command in the extracted folder. Check eligibility for Docker Desktop under its license terms.

```cmd
run-local.cmd
```

You can also run `powershell -NoProfile -File run-local.ps1`. Use `run-local.cmd -NoBuild` to reuse built images. The launcher validates the local engine, preserves existing credentials and data, and requires loopback HTTP settings. Follow the operations guide for remote or production deployment.

**On Linux**, install Docker Engine with the Compose plugin for a path without a Desktop subscription. **On macOS**, use Docker Desktop in Linux-container mode if eligible. Run the following from the extracted folder.

```sh
sh deploy/docker/setup.sh --non-interactive
cd deploy/docker
docker compose up -d --build
```

Docker supplies the build tools. The first build downloads dependencies and can take several minutes. From `deploy/docker`, check `docker compose ps -a` and the local API readiness endpoint before signing in. [API readiness](http://localhost:8080/health/ready)

Open Admin and sign in to tenant `root` as `admin@root.com` using the locally generated `SEED_ADMIN_PASSWORD` from your private `deploy/docker/.env`. Create your first workspace, then sign in to Dashboard with its identifier and administrator account. [Admin](http://localhost:8081) · [Dashboard](http://localhost:8082) · [Arabic/English first-run guide](docs/FIRST-RUN.md)

## Architecture

```mermaid
flowchart LR
    admin["Admin"] --> api["Authenticated ASP.NET Core API"]
    dashboard["Fleet Dashboard"] --> api
    api --> fleet["Fleet module · scoped operations"]
    fleet --> postgres["PostgreSQL · catalog and tenant data"]
    api --> storage["RustFS · files"]
    api --> valkey["Valkey · Data Protection"]
```

## Develop the application

The solution requires the SDK selected by `global.json`, Node.js matching the client manifests, and PostgreSQL. The included Aspire environment orchestrates local services when Docker is available.

```sh
npm ci --prefix clients/admin
npm ci --prefix clients/dashboard
dotnet build src/GhaylFleet.slnx -c Release
dotnet run --project src/Host/GhaylFleet.AppHost --launch-profile https
```

Development demo accounts and credentials are only for isolated development. Configure production secrets and service origins through the deployment environment.

The operations guide covers explicit migrations, deployment, backups, recovery and upgrades. The operator guide and API contract cover daily workflows and integrations. [Operations](docs/OPERATIONS.md) · [Operator guide](docs/OPERATOR-GUIDE.md) · [API contract](src/Modules/Fleet/API-CONTRACT.md) · [Development](DEVELOPMENT.md)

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

Ghayl Fleet builds on GhaylStack. The source retains the original license and component notices. See the security guide for private reporting and the changelog for the preview history. [License](LICENSE) · [Notice](NOTICE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Upstream](UPSTREAM.md) · [Security](SECURITY.md) · [Changelog](CHANGELOG.md)
