# Fleet with Docker Compose

**Start from a complete source download using Docker only.** Follow [First run · التشغيل الأول](../../docs/FIRST-RUN.md) for the Arabic/English walkthrough and initial workspace creation. [Download and verify v1.0.0](../../START-HERE.md#source-zip).

**للبداية من نسخة المشروع الكاملة، اتبع [دليل التشغيل الأول](../../docs/FIRST-RUN.md).** يعمل البناء داخل الحاويات؛ لا تحتاج تثبيت .NET أو Node.js أو Python على الجهاز لهذا المسار.

## Local evaluation

Use Docker Desktop with Linux containers on Windows/macOS, or Docker Engine with the Compose plugin on Linux. Verify `docker info` and `docker compose version`. The first build requires network access to the pinned image registries and package sources. Build time and resource use depend on the host; avoid running other heavy builds at the same time.

From the repository root on Linux/macOS:

```sh
cd deploy/docker
sh setup.sh --non-interactive
```

On Windows PowerShell:

```powershell
Set-Location deploy/docker
powershell -NoProfile -File .\setup.ps1 -NonInteractive
```

If device policy blocks the script, follow your organization's script-trust policy or local administrator's guidance. After setup succeeds, run from `deploy/docker`:

```sh
docker compose up -d --build
docker compose ps -a
docker compose logs --tail 80 migrator
```

The scripts prepare configuration only. They check Docker/Compose access, use `.env.example` as the variable list, generate independent cryptographic credentials, and validate Compose configuration before creating `.env`. Linux/macOS restrict the file to its owner; Windows applies an ACL for the current account. Credentials are never printed. Keep `.env` private and retain it with the installation.

An existing `.env` is validated without changing its contents or permissions. If `.env` is missing but the effective Compose project already has containers or volumes, setup refuses to replace its credentials. Restore the original file. Neither script starts/stops containers, migrates data, nor removes volumes.

`--non-interactive` and `-NonInteractive` are the automation forms; no prompt is required. An exported `COMPOSE_PROJECT_NAME` is honored. The default project is `ghaylfleet-local`; setup does not insert a competing project name into `.env`.

## Services and first sign-in

| Service | Default host endpoint | Purpose |
| --- | --- | --- |
| `admin` | <http://localhost:8081> | Platform, tenant, user and permission administration |
| `dashboard` | <http://localhost:8082> | Fleet operations within a workspace |
| `api` | <http://localhost:8080> | Authenticated API; `/health/live` and `/health/ready` |
| `migrator` | Internal, one-shot | Explicit migrations and initial root administrator seed |
| `postgres` | Internal | Application data and tenant catalog |
| `redis` | Internal | Cache, Data Protection keys and realtime coordination |
| `rustfs` | <http://localhost:9000> | S3 endpoint for browser uploads/downloads |
| `rustfs-init` | Internal, one-shot | Creates the uploads bucket and public-prefix policy |
| `mailpit` | <http://localhost:8025> | Local mail inbox; enabled by `mail-catcher` |

`migrator` and `rustfs-init` must finish successfully. Their exited state with code `0` is expected. Check API readiness and both web pages after the build completes. The PostgreSQL recipe and existing-data considerations are documented [here](postgres/README.md).

Open Admin with tenant **`root`**, email **`admin@root.com`**, and the generated **`SEED_ADMIN_PASSWORD`** from your local `.env` editor. Change the password after signing in. Create a tenant/workspace and its independent administrator, wait for provisioning to finish, then enter that workspace identifier in Dashboard. Root SuperAdmin is deliberately not a Dashboard account. See [First run](../../docs/FIRST-RUN.md) for the complete sequence.

## Local ports and origins

Setup uses HTTP `localhost` URLs. Published API, web and S3 ports bind to `GHAYL_BIND_HOST=127.0.0.1` by default; Mailpit also binds to loopback. PostgreSQL and Redis are not published to the host. Open the UI on the Docker host.

If a port is occupied, edit the matching pair in `.env`, rerun setup to validate, then start Compose:

| Port setting | Matching browser URL |
| --- | --- |
| `GHAYL_API_PORT` | `GHAYL_API_URL` |
| `GHAYL_ADMIN_PORT` | `GHAYL_ADMIN_URL` |
| `GHAYL_DASHBOARD_PORT` | `GHAYL_DASHBOARD_URL` |
| `GHAYL_S3_PORT` | `GHAYL_S3_PUBLIC_URL` |

`GHAYL_MAILPIT_PORT` changes the local inbox port. Keep browser origins consistent: `localhost` and `127.0.0.1` are different origins. Runtime web configuration is available at `/config.json`; API and storage CORS use the configured frontend origins.

For an independent second installation, export a different `COMPOSE_PROJECT_NAME` before running setup and Compose, use a separate source directory/configuration, and choose unused host ports. A new project creates separate data volumes; it does not migrate an existing installation.

## Mail and language

The generated local configuration enables `COMPOSE_PROFILES=mail-catcher` and sends mail to Mailpit on the Compose network. Read confirmation, welcome and password-reset messages at the local inbox. They are not delivered to external recipients. Keep this inbox on loopback because it contains account-recovery links.

For real delivery, configure `GHAYL_SMTP_HOST`, `GHAYL_SMTP_PORT`, `GHAYL_SMTP_USERNAME`, `GHAYL_SMTP_PASSWORD`, `GHAYL_SMTP_SECURITY` and an allowed `GHAYL_MAIL_FROM`. Typical provider modes are `StartTls` on port 587 or `SslOnConnect` on port 465; use your provider's instructions. Remove the `mail-catcher` profile and stop the old catcher when moving to a real provider. Test delivery before onboarding users.

Users can switch between Arabic and English in the interface. To choose the initial language, add the documented optional `GHAYL_DEFAULT_LANGUAGE=ar-OM` or `GHAYL_DEFAULT_LANGUAGE=en-US` setting from `.env.example`.

## Production targets

Use the [operations guide](../../docs/OPERATIONS.md) for installation acceptance, secret management, backups, upgrades and rollback. Local HTTP settings are for evaluation. Production requires operator-owned TLS, exact public origins, working SMTP, monitoring and tested recovery.

If the proxy runs on this host, retain loopback bindings and route your HTTPS origins to the corresponding ports. Only change `GHAYL_BIND_HOST` when the target network design requires it; restrict access appropriately. Configure all four public URLs in `.env` to match what browsers actually use.

Presigned uploads/downloads go directly from the browser to the S3 endpoint. The proxy must preserve the original `Host` header because it is included in the signature. `GHAYL_S3_PUBLIC_URL` must match that endpoint, and storage CORS must allow the two web origins.

The bucket is **`ghaylfleet-uploads`**. `rustfs-init` grants anonymous reads only under `public/*`, used for public assets such as avatars. Private operational files belong under `private/` and use authorized, expiring presigned URLs. An accessible S3 port does not make private keys public.

## Pause, update and back up

To pause without removing data, run `docker compose stop`. Resume with `docker compose up -d` from the same directory and configuration.

Before an update, record the reviewed commit and current configuration, back up all tenant databases and uploads, preserve Data Protection material, and rehearse migration on an isolated restore. Build and deploy the matching application/migrator version as described in [Operations](../../docs/OPERATIONS.md#upgrade-and-rollback). Changing a seed password in `.env` does not update an already-created user's password.

Compose scopes `pg18_alpine_data`, `redis_data` and `rustfs_data` to the project. Do not treat a live PostgreSQL directory archive as a verified database backup. Use the coordinated backup and isolated restore procedure in [Operations](../../docs/OPERATIONS.md#backups), include separately configured tenant databases, and coordinate uploaded files and Data Protection keys with the database recovery point. Retain source volumes until recovery is verified.

## Sharing a Redis server

For managed services, update the service connections and dependency configuration deliberately; the bundled `.env` targets Compose's own PostgreSQL, Redis and S3 services. Use the same Redis configuration on API and migrator.

If Redis is shared with another application/environment, configure a unique `GHAYL_REDIS_KEY_PREFIX` on API and migrator. A separate Redis database index does not separate pub/sub channels. The prefix also changes the Data Protection key-ring location from `DataProtection-Keys` to `<prefix>:DataProtection-Keys`.

For an existing installation, copy and verify the current key ring at the new namespace **before** restarting with the new prefix. Losing that ring can invalidate protected account links/cookies and stored webhook signing secrets. Expect a cold cache; old and new replicas use different realtime channels during a rolling change. Plan and verify this as a migration, not a routine credential reset.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Docker or Compose is unavailable | Start Docker Desktop/the Docker service; verify `docker info` and `docker compose version`. Use Linux containers. |
| Setup reports an existing installation with missing `.env` | Restore the original configuration. For a separate evaluation, use a new project, source directory and ports. |
| Required setting is missing | Compare your existing `.env` with `.env.example`; setup will not fill or overwrite an existing file. Run `docker compose config --quiet` locally after editing. |
| A port is already allocated | Update its port and matching URL together, or stop the conflicting service. |
| Root is rejected by Dashboard | Use Admin to create a workspace, then sign into Dashboard with that workspace administrator and tenant identifier. |
| Migrator fails or API is not ready | Inspect `docker compose ps -a` and logs for `migrator`, `postgres`, `redis`, `rustfs-init` and `api`. Keep the source volumes intact. |
| PostgreSQL rejects a password after editing `.env` | Existing database credentials do not change with an environment edit. Restore the matching configuration or perform an explicit credential rotation; retain the database. |
| Web login reports CORS errors | Match the browser origins to `GHAYL_ADMIN_URL` and `GHAYL_DASHBOARD_URL`; check `GHAYL_API_URL` in `/config.json`. |
| Upload fails with CORS or `SignatureDoesNotMatch` | Check the S3 public URL, allowed frontend origins and proxy `Host` forwarding. |
| A public image returns `AccessDenied` | Confirm its key is under `public/` and `rustfs-init` completed successfully for `ghaylfleet-uploads`. |
| Email is absent from a real mailbox | Local mode uses Mailpit. For an external provider, verify SMTP security mode, credentials, sender and actual delivery. |

Configuration inspection and service logs can contain operational details; share only the relevant redacted error when requesting support. See [platform support](../../KNOWN-LIMITATIONS.md) for the tested host configuration.

## Updating an existing installation

Use the GHAYL_ names in the new example. Compose accepts earlier environment names as fallbacks. Keep a single definition for each value. Preserve the existing project name, database, storage bucket, key ring, queue names and tenant settings. Update all API instances before deploying the new web clients. Sign in again after the upgrade. The portal uses product-specific browser keys and does not copy credentials from other applications. Keep existing Terraform backend and resource names when upgrading infrastructure. Inspect the plan before applying changes.

## تحديث تثبيت قائم

استخدم أسماء GHAYL_ الموجودة في ملف المثال، واحتفظ بتعريف واحد فقط لكل قيمة. يقبل Compose الأسماء السابقة عند غياب الأسماء الجديدة. حافظ على اسم المشروع وقاعدة البيانات ومخزن الملفات ومفاتيح الحماية وأسماء الطوابير وإعدادات المؤسسات. حدّث جميع الخوادم قبل الواجهات، ثم سجّل الدخول مجددًا. لا تنقل الواجهة بيانات دخول محفوظة باسم تطبيق آخر. حافظ على أسماء موارد Terraform ومخزن الحالة وراجع الخطة قبل التطبيق.
