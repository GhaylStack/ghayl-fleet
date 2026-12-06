# Installation, backup and upgrades

## Deployment decision

The repository remains private during acceptance. Use docs/DELIVERY-STATUS.md for actual evidence. This guide describes the delivered deployment path; each target installation still needs an environment-specific acceptance run.

The application consists of API, one-shot DbMigrator, Dashboard and Admin. PostgreSQL stores application and tenant data; Redis supports shared caching and data protection; the included S3-compatible store holds uploads. TLS termination belongs to the operator.

## Prepare an installation

1. Check out an exact reviewed commit.
2. Copy deploy/docker/.env.example to a local .env ignored by git.
3. Supply independent PostgreSQL, Redis, storage, signing, administrator and job-console credentials. Use the target secret manager for deployment.
4. Set exact API, Dashboard, Admin and storage origins. Configure working SMTP with an allowed sender domain. The bundled Mailpit catches mail locally and does not deliver to users.
5. Review persistent volumes, network exposure and storage policy. Public upload paths are intentionally public; private operational documents belong in private storage.
6. Put services behind TLS and restricted network access.

From deploy/docker:

```sh
docker compose config --quiet
docker compose build
docker compose up -d
docker compose ps
docker compose logs --tail 100 migrator
```

The migrator must finish successfully before API traffic is admitted. It applies explicit schema migrations and the initial seed. API startup does not migrate databases.

### Create the first workspace

1. Open **Admin**, select the `root` tenant and sign in with the configured initial administrator account (`admin@root.com`). Rotate its password.
2. Create a tenant/workspace through Admin's tenant management. Choose its identifier and an independent workspace administrator account. Wait for provisioning to complete successfully before opening its operational application.
3. Open **Dashboard**, enter that workspace identifier in the tenant field, and sign in with its workspace administrator. The root SuperAdmin account is deliberately rejected by Dashboard and belongs in Admin.
4. In Fleet settings, select Personal, Team or Organization and review approval, driver assignment, currency, time zone and units. Create the roles and users needed for daily work; organizational units are optional for a simple personal workspace.

`FSH_DEFAULT_TENANT` pre-fills the login field; it does not create a workspace or grant access. Keep the platform administrator's `root` sign-in distinct from the workspace used for Fleet operations.

ابدأ من Admin بحساب الإدارة المركزية لإنشاء مساحة العمل وانتظر اكتمال تجهيزها. بعدها ادخل Dashboard بمعرّف مساحة العمل وحساب مسؤولها، ثم اضبط نمط الاستخدام وقواعد التشغيل. حساب `root` المركزي مخصص للإدارة ولا يدخل لوحة التشغيل.

Check /health/live and /health/ready, login, permission denial, vehicle creation, one booking, maintenance, CSV import/export and private-file access. Verify both Arabic and English on desktop and mobile widths. Confirm mail delivery using a test account.

## Backups

Back up the tenant catalog and every configured tenant database, plus uploads and required data-protection material. For the default single database, run a logical backup from the PostgreSQL container:

```sh
docker compose exec -T postgres sh -c 'PGPASSWORD="$POSTGRES_PASSWORD" pg_dump -U ghaylfleet -d ghaylfleet-db -Fc' > ghaylfleet-db.dump
```

Keep dumps encrypted and access-controlled outside the application host. Preserve object versions or take a coordinated file backup. Document retention and recovery objectives. A successful dump is not a verified restore.

For a drill, restore to an isolated new database/environment. Never overwrite the live database to test a backup. Confirm record counts, tenant boundaries, attachments, login and operational history, then record the date and evidence. The operator must include separate tenant databases when configured; the example command covers only the default database.

The disposable **downloaded-installation acceptance** script (`scripts/acceptance-recovery.sh`) is distinct from the production backup procedure. It enumerates and backs up every non-template application database in its dedicated Docker PostgreSQL cluster, creates a **second physical test database with a synthetic marker**, and must recover the marker and full database inventory into fresh volumes. It also restores Valkey/Data Protection material and RustFS files, retests login and data isolation, and repeats the migrator. No data from real users is used. This is an acceptance test, not an unattended production backup service. **Tenant databases hosted on other PostgreSQL servers, point-in-time recovery, retention, previous-version upgrades and real SMTP/TLS/storage providers are separate operational gates** and are not validated by this local test.

## Upgrade and rollback

1. Record the current commit, image digests and configuration.
2. Back up and verify recoverability.
3. Review changed migrations and breaking configuration/contract changes.
4. Rehearse the upgrade on a restored copy.
5. Drain writes if required by the migration, run DbMigrator once, then deploy the matching API and clients.
6. Check readiness and the acceptance journey before reopening normal traffic.

Rolling back application binaries does not automatically undo a schema change. Review backward compatibility; use a tested forward repair or restore the coordinated backup when necessary. Do not run destructive down-migrations against live records without a reviewed recovery plan.

## Monitoring and maintenance

Track readiness failures, server errors, failed logins, rejected mutations, background-job failures and storage/mail errors. Protect observability data because it can contain operational context. Review overdue maintenance and document expiry from Fleet's action center; these records are distinct from infrastructure monitoring.

Keep platform administration separate from routine operations. Remove unused accounts promptly, review permissions periodically and rotate exposed credentials. Maintain current dependency and container scans for the exact release candidate.

## Public launch

Public visibility, Pages, package/container publication and official release tags require the owner's publication decision. A private repository commit or a polished product page does not by itself establish production readiness.
