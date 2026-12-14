<p align="center">
  <a href="https://ghaylstack.github.io/ghayl-fleet/index.en.html"><img src="branding/showcase/cover.svg" width="100%" alt="Ghayl Fleet · Vehicles, trips and maintenance"></a>
</p>

<p align="center"><strong>Follow each vehicle from booking to service.</strong><br>
Ghayl Fleet is an open-source .NET 11 application for managing vehicles, driver schedules and operating costs on your own server. Work in English or Arabic, with support for right-to-left layouts.</p>

<p align="center">
  <a href="https://ghaylstack.github.io/fleet-demo/?lang=en"><strong>Try booking a trip →</strong></a> ·
  <a href="https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/ghayl-fleet-v1.1.0.zip"><strong>Download source ZIP · v1.1.0</strong></a> ·
  <a href="#run-locally"><strong>Run locally →</strong></a>
</p>

<p align="center">
  <a href="https://ghaylstack.github.io/easy/?app=fleet&amp;lang=en#install">Setup options</a> ·
  <a href="https://ghaylstack.github.io/ghayl-fleet/index.en.html#tour">Product tour</a> ·
  <a href="https://ghaylstack.github.io/ghayl-fleet/docs/en/">Fleet handbook</a> ·
  <a href="START-HERE.md#source-zip">Verify the ZIP</a>
</p>

<p align="center">
  <a href="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/ci.yml"><img alt="Fleet acceptance" src="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml"><img alt="Installation and recovery" src="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml/badge.svg?branch=main"></a>
</p>

<p align="center"><strong>English</strong> · <a href="README.ar.md">العربية</a> · <a href="https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.1.0">Release v1.1.0</a></p>

## Explore Ghayl Fleet

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="branding/showcase/fleet-overview-en-dark.png">
  <img src="branding/showcase/fleet-overview-en.png" width="100%" alt="Fleet overview with 24 sample vehicles, six active trips and maintenance alerts">
</picture>

See which vehicles are available, which trips are underway and which work orders need attention. This is the dashboard running with simulated sample data.

<p align="center"><a href="branding/showcase/fleet-overview-en.png">Light theme</a> · <a href="branding/showcase/fleet-overview-en-dark.png">Dark theme</a> · <a href="site/assets/tour/route-en.png">Trip estimate</a> · <a href="docs/marketing/previews/real-vehicle-ar-desktop.png">Vehicle record in Arabic</a> · <a href="docs/marketing/previews/real-overview-ar-mobile.png">Mobile overview in Arabic</a></p>

The vehicle and mobile views show an earlier web build. The [optional route estimate](https://ghaylstack.github.io/ghayl-fleet/docs/en/routing/) uses local map data for part of Mutrah, Oman.

### Try it in your browser

[Book a sample vehicle](https://ghaylstack.github.io/fleet-demo/?lang=en), change the return reading and compare the actual distance with the estimate. In the [fleet cost example](https://ghaylstack.github.io/ghayl-fleet/index.en.html#fleet-example), deselect the parked pickup. The rate drops from OMR 0.167 to OMR 0.117 per kilometre because the service bill drops out and the distance stays the same.

## What you can manage

Start with one vehicle or share a fleet across teams. Choose a personal, team or organization [workspace](https://ghaylstack.github.io/ghayl-fleet/docs/en/workspace/) and decide when a trip needs approval or a named driver.

| Task | What you can do |
| --- | --- |
| [Vehicles](https://ghaylstack.github.io/ghayl-fleet/docs/en/vehicles/) | Preview a [CSV import](https://ghaylstack.github.io/ghayl-fleet/docs/en/import/), check documents and readiness, and open a vehicle record by QR after signing in. |
| [Trips and bookings](https://ghaylstack.github.io/ghayl-fleet/docs/en/trips/) | Find an available vehicle and driver, resolve calendar conflicts and record [temporary assignments](https://ghaylstack.github.io/ghayl-fleet/docs/en/assignments/) without changing ownership. |
| [Inspections](https://ghaylstack.github.io/ghayl-fleet/docs/en/inspections/) | Turn defects into work orders. Schedule [recurring service](https://ghaylstack.github.io/ghayl-fleet/docs/en/maintenance/) by date, distance or engine hours. |
| [Parts and purchasing](https://ghaylstack.github.io/ghayl-fleet/docs/en/parts/) | Receive stock, issue parts to a repair and track individual [tires](https://ghaylstack.github.io/ghayl-fleet/docs/en/tires/) and [warranties](https://ghaylstack.github.io/ghayl-fleet/docs/en/warranties/). |
| [Fuel and charging](https://ghaylstack.github.io/ghayl-fleet/docs/en/charging/) | Record litres and kWh separately. Match [fuel-card transactions](https://ghaylstack.github.io/ghayl-fleet/docs/en/fuel-cards/) to existing entries without counting costs twice. |
| [Reports](https://ghaylstack.github.io/ghayl-fleet/docs/en/reports/) | Trace costs to repairs, fuel, charging and [other expenses](https://ghaylstack.github.io/ghayl-fleet/docs/en/expenses/). Export the selected period as CSV, XLSX or PDF with the required permissions. |

### From booking to cost per kilometre

Schedule a trip and record **1,000 km** at departure and **1,025 km** on return. Completing the trip adds **25 km** to the report. Fleet divides recorded costs by the distance of completed trips in the selected period.

![Trip request, approval when required, scheduling, actual readings and the resulting distance in the report](branding/showcase/request.svg)

## Architecture

![Admin, Dashboard and the Expo development client use the Fleet API with PostgreSQL, Valkey and RustFS](branding/showcase/system.svg)

Admin manages workspaces and accounts. Dashboard handles daily operations. The [ASP.NET Core API](https://ghaylstack.github.io/ghayl-fleet/docs/en/architecture/) checks each request against workspace, role and organizational scope before saving a booking. PostgreSQL stores records, Valkey supports caching and key storage, and RustFS holds uploaded files.

<a id="run-locally"></a>

## Get started · v1.1.0

[Verify the ZIP](START-HERE.md#source-zip) and extract it to a short, writable path. Use Docker with Linux containers, Compose v2 and an internet connection for the first build. If you already have data, follow the [upgrade guide](https://ghaylstack.github.io/ghayl-fleet/docs/en/upgrade/) before running setup.

**Windows with Docker Desktop** · Run in the extracted release folder.

```powershell
.\run-local.cmd
```

**Linux or WSL2** · Start in the extracted release folder on the Linux filesystem.

```sh
cd deploy/docker
sh setup.sh --non-interactive
docker compose up -d --build
docker compose ps -a
```

Wait for `migrator` and `rustfs-init` to exit with code `0` and check [API readiness](http://localhost:8080/health/ready).

1. Open [Admin](http://localhost:8081) and sign in to `root` as `admin@root.com`. Read `SEED_ADMIN_PASSWORD` locally in `deploy/docker/.env` and change the password after signing in.
2. Create a workspace with its own administrator account and wait for provisioning to finish.
3. Open [Dashboard](http://localhost:8082) with the workspace ID and its administrator account. Set the time zone, currency and units before adding vehicles.

Keep `.env` private and the local endpoints on loopback. Review [deployment](https://ghaylstack.github.io/ghayl-fleet/docs/en/deployment/) and [backup and recovery](https://ghaylstack.github.io/ghayl-fleet/docs/en/backup/) before making Fleet available over a network.

<details>
<summary>Develop with Aspire and explore the source</summary>

Use the [SDK selected by the project](global.json), Node.js compatible with both web clients, npm and Docker. Run these commands from the source root.

```sh
npm ci --prefix clients/admin
npm ci --prefix clients/dashboard
dotnet build src/GhaylFleet.slnx -c Release
dotnet run --project src/Host/GhaylFleet.AppHost --launch-profile https
```

Open the endpoints shown in [Aspire](https://ghaylstack.github.io/ghayl-fleet/docs/en/development/). Keep development accounts in an isolated environment.

| Path | Responsibility |
| --- | --- |
| `src/Modules/Fleet` | Fleet business rules, persistence and API |
| `clients/dashboard` | Operational application |
| `clients/admin` | Tenant, identity and platform administration |
| `clients/mobile` | Native client source and development checks |
| `site` | Bilingual product site |
| `docs` | Product, operations and acceptance documentation |

</details>

**Development features outside v1.1.0** · [Command line](docs/CLI.md) · [Review costs without distance](docs/COST-REVIEW.md)

## Release quality

The [v1.1.0 acceptance record](docs/acceptance/v1.1.0.md) covers the web app and server. [GitHub Actions](https://github.com/GhaylStack/ghayl-fleet/actions) shows current checks, including installation and recovery. The [Expo client](https://ghaylstack.github.io/ghayl-fleet/docs/en/mobile/) is available as development source. Physical phones, tracking equipment and diagnostic adapters still require [field validation](KNOWN-LIMITATIONS.md).

## Documentation and community

| I want to… | Go to |
| --- | --- |
| Set up or troubleshoot Fleet | [Download and verify](https://ghaylstack.github.io/ghayl-fleet/docs/en/releases/) · [First run](docs/FIRST-RUN.md) · [Startup checks](https://ghaylstack.github.io/ghayl-fleet/docs/en/troubleshooting/) |
| Run daily operations | [Operator guide](docs/OPERATOR-GUIDE.md) · [Permissions](https://ghaylstack.github.io/ghayl-fleet/docs/en/permissions/) · [Maintenance outlook](https://ghaylstack.github.io/ghayl-fleet/docs/en/outlook/) |
| Connect other services | [Optional integrations](docs/integrations/README.md) · [Devices](https://ghaylstack.github.io/ghayl-fleet/docs/en/devices/) · [API examples](https://ghaylstack.github.io/ghayl-fleet/docs/en/api/) · [API contract](src/Modules/Fleet/API-CONTRACT.md) |
| Develop or deploy Fleet | [Developer guide](DEVELOPMENT.md) · [Tests](https://ghaylstack.github.io/ghayl-fleet/docs/en/testing/) · [Operations](docs/OPERATIONS.md) · [Changelog](CHANGELOG.md) |
| Suggest a feature or report a problem | [Issues](https://github.com/GhaylStack/ghayl-fleet/issues) · [Accessibility](.github/ACCESSIBILITY.md) · [Contributing](CONTRIBUTING.md) · [Private security reports](SECURITY.md) |

Ghayl Fleet builds on [GhaylStack](UPSTREAM.md) and uses the [MIT license](LICENSE). See [NOTICE](NOTICE) and [third-party notices](THIRD-PARTY-NOTICES.md) for credits.
