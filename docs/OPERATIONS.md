# Installation, backup and upgrades

## Deployment

For the local Compose installation, follow [first run](FIRST-RUN.md). For a network deployment, configure the target environment before starting the services.

The application consists of API, one-shot DbMigrator, Dashboard and Admin. PostgreSQL stores application and tenant data; Valkey (service `redis`) supports shared caching and data protection; the included S3-compatible store holds uploads. TLS termination belongs to the operator.

## Prepare an installation

1. [Verify and extract the source ZIP](../START-HERE.md#source-zip) or check out the corresponding tag.
2. On a new installation, prepare a private `deploy/docker/.env` from `deploy/docker/.env.example`. Restrict access to the operator. Retain the original configuration for existing installations.
3. Supply independent PostgreSQL, Redis, storage, signing, administrator and job-console credentials. Use the target secret manager for deployment.
4. Set exact API, Dashboard, Admin and storage origins. Configure working SMTP with an allowed sender domain. The bundled Mailpit catches mail locally and does not deliver to users.
5. Review persistent volumes, network exposure and storage policy. Public upload paths are intentionally public; private operational documents belong in private storage.
6. Put services behind TLS and restricted network access.

From deploy/docker:

```sh
docker compose config --quiet
docker compose build
docker compose up -d
docker compose ps -a
docker compose logs --tail 100 migrator
```

The migrator must finish successfully before API traffic is admitted. It applies explicit schema migrations and the initial seed. API startup does not migrate databases.

### Create the first workspace

1. Open **Admin**, select the `root` tenant and sign in with the configured initial administrator account (`admin@root.com`). Rotate its password.
2. Create a tenant/workspace through Admin's tenant management. Choose its identifier and an independent workspace administrator account. Wait for provisioning to complete successfully before opening its operational application.
3. Open **Dashboard**, enter that workspace identifier in the tenant field, and sign in with its workspace administrator. The root SuperAdmin account is deliberately rejected by Dashboard and belongs in Admin.
4. In Fleet settings, select Personal, Team or Organization and review approval, driver assignment, currency, time zone and units. Create the roles and users needed for daily work; organizational units are optional for a simple personal workspace.

`GHAYL_DEFAULT_TENANT` pre-fills the login field; it does not create a workspace or grant access. Keep the platform administrator's `root` sign-in distinct from the workspace used for Fleet operations.

ابدأ من Admin بحساب الإدارة المركزية لإنشاء مساحة العمل وانتظر اكتمال تجهيزها. بعدها ادخل Dashboard بمعرّف مساحة العمل وحساب مسؤولها، ثم اضبط نمط الاستخدام وقواعد التشغيل. حساب `root` المركزي مخصص للإدارة ولا يدخل لوحة التشغيل.

Check /health/live and /health/ready, login, permission denial, vehicle creation, one booking, maintenance, CSV import/export and private-file access. Verify both Arabic and English on desktop and mobile widths. Confirm mail delivery using a test account.

## Backups

Before restoring offline volume copies, [verify the original SHA-256 manifest](../site/handbook/en/backup.md) with [the backup integrity tool](../scripts/backup_integrity.py). Run the check against a trusted manifest recorded when the backup was made.

قبل استعادة النسخ المحفوظة من وحدات التخزين، [تحقّق من بصمات الملفات](../site/handbook/ar/backup.md) باستخدام السجل الأصلي المحفوظ عند النسخ.

### Local Compose installation

1. Record the release, image versions, Compose project name and storage locations. Keep an encrypted copy of `deploy/docker/.env` and any external keys with restricted access.
2. Schedule downtime. Block new writes and allow active requests and jobs to finish. From `deploy/docker` run `docker compose stop` and check `docker compose ps -a`. Confirm a clean shutdown before taking an offline snapshot.
3. Use your volume backup tool to copy **all three** project volumes together, preserving ownership and permissions. `pg18_alpine_data` holds PostgreSQL including the catalog and local tenant databases. `redis_data` holds Valkey and Data Protection keys. `rustfs_data` holds uploaded objects. Use `docker volume ls` to check the project prefix. Include external tenant databases and storage in the same recovery window if configured. Encrypt the copies, verify their checksums and store them off the host.
4. Start the original installation with `docker compose up -d` and check readiness. Keep the configuration and volumes intact. **`docker compose down -v` deletes data.**
5. Test recovery on an isolated Docker host with empty volumes, matching versions and no connections to live databases, storage or mail. Restore the volume set and configuration while services are stopped. Keep external integrations isolated. Start the services and check the migrator, readiness, sign-in, tenant isolation, record counts, operational history and a private file download. Record the outcome and recovery time. Never test a restore over the live installation.

For logical backups, include PostgreSQL roles, the catalog and every separate tenant database, alongside matching object storage and key material. A dump of the default database alone omits tenants using dedicated databases. Set retention and point-in-time recovery policies for your environment.

### النسخ الاحتياطي والاستعادة

1. سجّل الإصدار وصور الخدمات واسم مشروع Compose ومواقع التخزين. احفظ نسخة مشفّرة من `deploy/docker/.env` والمفاتيح الخارجية وقيّد الوصول إليها.
2. خصّص فترة صيانة وأوقف الكتابات الجديدة وانتظر اكتمال الطلبات والمهام الجارية. من `deploy/docker` نفّذ `docker compose stop` ثم `docker compose ps -a` وتحقّق من توقف الخدمات بصورة سليمة.
3. انسخ وحدات تخزين المشروع الثلاث معًا مع حفظ الملكية والصلاحيات. تشمل `pg18_alpine_data` دليل مساحات العمل وقواعد PostgreSQL المحلية، وتشمل `redis_data` مفاتيح حماية البيانات في Valkey، وتحفظ `rustfs_data` الملفات المرفوعة. تحقّق من بادئة المشروع عبر `docker volume ls`. ضمّن قواعد البيانات والتخزين الخارجي في الفترة نفسها عند استخدامهما. شفّر النسخ وتحقّق من بصماتها واحفظها خارج الجهاز.
4. أعِد التشغيل باستخدام `docker compose up -d` وتحقّق من الجاهزية. **يحذف الأمر `docker compose down -v` البيانات.**
5. اختبر الاستعادة على مضيف Docker معزول بوحدات فارغة وإصدارات مطابقة. استعد الوحدات والإعدادات قبل التشغيل واعزل اتصالات البيانات والتخزين والبريد والتكاملات عن الإنتاج. تحقّق من نجاح الترحيل والجاهزية والدخول وعزل مساحات العمل وأعداد السجلات وسجل العمليات وتنزيل ملف خاص. سجّل النتيجة وزمن الاستعادة. تجنّب الاستعادة فوق النظام العامل.

عند استخدام النسخ المنطقي احفظ أدوار PostgreSQL والدليل وكل قاعدة بيانات مستقلة مع الملفات والمفاتيح المقابلة. لا تكفي نسخة القاعدة الافتراضية لمساحات العمل ذات القواعد المستقلة.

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
