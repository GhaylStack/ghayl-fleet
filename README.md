<p align="center">
  <a href="https://ghaylstack.github.io/ghayl-fleet/index.en.html"><img src="branding/showcase/cover.svg" width="100%" alt="Ghayl Fleet · Vehicles, trips and maintenance"></a>
</p>

<p align="center"><strong>Follow each vehicle from booking to service.</strong><br>
Manage vehicles, driver schedules and operating costs on your own server. Work in English or Arabic without a required paid subscription.</p>

<p align="center">
  <a href="START-HERE.md#source-zip"><strong>Verify and start</strong></a> ·
  <a href="https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/ghayl-fleet-v1.1.0.zip"><strong>Download ZIP</strong></a> ·
  <a href="https://ghaylstack.github.io/ghayl-fleet/docs.en.html"><strong>Guide</strong></a> ·
  <a href="https://ghaylstack.github.io/ghayl-fleet/index.en.html">Website</a> ·
  <a href="https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.1.0">v1.1.0</a>
</p>

<p align="center">
  <a href="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/ci.yml"><img alt="Fleet acceptance" src="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml"><img alt="Installation and recovery" src="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml/badge.svg?branch=main"></a>
</p>

<p align="center"><strong>English</strong> · <a href="README.ar.md">العربية</a></p>

# Ghayl Fleet

Start with one vehicle or organize multiple units. Choose a personal, team or organization profile, then set the workspace currency, time zone and approval policy.

## Explore Ghayl Fleet

Review an optional OSRM trip estimate in the English desktop interface using sample records.

<p align="center">
  <a href="site/assets/tour/route-en.png"><img src="site/assets/tour/route-en.png" width="100%" alt="Trip estimate in the English desktop interface"></a>
</p>

### More screens · the Arabic workspace

These screenshots demonstrate the Arabic interface in an earlier web build connected to PostgreSQL with synthetic records. The vehicle page shows the saved odometer after a 25 km trip. The phone image shows a mobile browser.

<p align="center">
  <a href="docs/marketing/previews/real-overview-ar-mobile.png"><img src="docs/marketing/previews/real-overview-ar-mobile.png" width="23%" alt="Mobile browser overview with synthetic data"></a>
  <a href="docs/marketing/previews/real-vehicle-ar-desktop.png"><img src="docs/marketing/previews/real-vehicle-ar-desktop.png" width="73%" alt="Synthetic vehicle after reloading its record"></a>
</p>

## What you can manage

| Task | What you can do |
| --- | --- |
| Prepare vehicles | Map CSV columns, preview import errors, check documents and readiness, and open a vehicle record by QR after signing in. |
| Dispatch | Check availability against the calendar, approve and schedule trips, resolve conflicts and record departure and return readings. |
| Maintain vehicles | Turn inspection defects into work orders and track service intervals, stock, parts, warranties and tires. |
| Track costs | Record fuel in litres and charging in kWh. Reconcile fuel-card CSV transactions against existing entries. |
| Report | Select the date range and vehicle scope, then export CSV, XLSX or PDF with the appropriate permissions. |

The web app and server run independently. Distance and duration estimates require optional OSRM setup and regional road data. See [optional integrations](docs/integrations/README.md) and [support limits](KNOWN-LIMITATIONS.md) for tracking, diagnostics and native mobile clients.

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

## Start locally

[Verify and extract the ZIP](START-HERE.md#source-zip) into a short path. Use Docker with Linux containers, Compose v2 and an internet connection for the first build. [First run](docs/FIRST-RUN.md) · [Upgrade an existing installation](docs/FIRST-RUN.md#upgrade)

**Windows with Docker Desktop** — from the extracted release folder

```powershell
.\run-local.cmd
```

**Linux / WSL2**

```sh
cd deploy/docker
sh setup.sh --non-interactive
docker compose up -d --build
docker compose ps -a
```

Wait for `migrator` and `rustfs-init` to exit with code `0` and check [API readiness](http://localhost:8080/health/ready).

1. Open [Admin](http://localhost:8081) and sign in to `root` as `admin@root.com`. Read `SEED_ADMIN_PASSWORD` locally in `deploy/docker/.env` and change the password after signing in.
2. Create a workspace with its own administrator account and wait for provisioning to finish.
3. Open [Dashboard](http://localhost:8082) and sign in with the workspace identifier and its administrator account. Set the time zone, currency and units before adding vehicles.

Keep `.env` private and the local endpoints on loopback. Read [operations and backups](docs/OPERATIONS.md) before exposing the system to a network.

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
| `clients/mobile` | Native client source and development checks |
| `site` | Bilingual product site |
| `docs` | Product, operations and acceptance documentation |

## License and credits

Ghayl Fleet builds on GhaylStack. The source retains the original license and component notices. See the security guide for private reporting and the changelog for the release history. [License](LICENSE) · [Notice](NOTICE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Upstream](UPSTREAM.md) · [Security](SECURITY.md) · [Changelog](CHANGELOG.md)
