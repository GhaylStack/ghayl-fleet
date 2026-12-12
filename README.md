# Ghayl Fleet

[العربية](README.ar.md) · [Website](https://ghaylstack.github.io/ghayl-fleet/) · [Release v1.0.0](https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.0.0) · [Download ZIP](https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.0.0/ghayl-fleet-v1.0.0.zip) · [First run](docs/FIRST-RUN.md)

Manage vehicles, drivers, trips and maintenance in a self-hosted workspace in English or Arabic. The web app and server run without a paid subscription.

- Check the calendar and driver and vehicle availability before booking.
- Schedule inspections and recurring service, manage work orders and track parts.
- Record liquid fuel in litres and EV charging in kWh, with separate costs.
- Preview vehicle CSV imports and export filtered reports to CSV, XLSX and PDF with the appropriate permissions.

The stable release covers the web app and server. See [support limits](KNOWN-LIMITATIONS.md) for native mobile apps, tracking, routing and OBD-II.

## Start locally

[Verify and extract the archive](START-HERE.md#source-zip). Use Docker with Linux containers, Compose v2 and internet access for the first build. Run these commands from the extracted folder on Linux or WSL2.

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
| `clients/mobile` | Native client source and development checks |
| `site` | Bilingual product site |
| `docs` | Product, operations and acceptance documentation |

## License and credits

Ghayl Fleet builds on GhaylStack. The source retains the original license and component notices. See the security guide for private reporting and the changelog for the release history. [License](LICENSE) · [Notice](NOTICE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Upstream](UPSTREAM.md) · [Security](SECURITY.md) · [Changelog](CHANGELOG.md)
