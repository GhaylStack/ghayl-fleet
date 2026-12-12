# Windows acceptance · قبول Windows

**NOT RUN on real Windows Docker Desktop as of 2026-12-07.** [Integrated draft #14](https://github.com/GhaylStack/ghayl-fleet/pull/14) passed [code CI](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47704447349) and [Linux installed acceptance](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47704447148). [Durable evidence](acceptance/integrated-candidate-20261207.json) records the exact result; Windows used fake Docker, not a real engine.

**الحالة:** لم يُنفذ اختبار Windows الفعلي. استخدم جهازًا أو آلة افتراضية معزولة لا تحتوي بيانات إنتاج أو تثبيت Fleet سابقًا، مع Docker Desktop بوضع Linux containers وترخيص مناسب. سجل إصدار Windows وDocker وCompose ومعرّف النسخة وSHA-256 لملف ZIP محليًا. لا ترفع الأرشيف أو بيانات الاعتماد.

## Procedure / خطوات القبول

Download the exact private release candidate (currently `e668efc56af004ece0bc9ba66a5f04251f05d3de`), extract into a fresh directory, and open PowerShell at its root. Use the default ports unless explicitly documenting different ones.

```powershell
docker version
docker compose version
docker info --format '{{.OSType}}'
.\run-local.cmd
if ($LASTEXITCODE -ne 0) { throw 'Startup failed' }
Push-Location deploy/docker
try {
    docker compose ps -a
    (Invoke-WebRequest -UseBasicParsing -Uri 'http://localhost:8080/health/ready').StatusCode
} finally { Pop-Location }
```

The Docker engine OS must be linux. Resolve failures rather than bypassing script trust or the Chromium sandbox. Read the initial password only in a local editor, follow [first run](FIRST-RUN.md), and use synthetic operational records.

| ID | Required observation / شرط القبول | Evidence / الدليل |
| --- | --- | --- |
| W01 | Clean source ZIP, exact candidate and fresh environment | Commit, archive hash, host versions |
| W02 | One-command build and startup | Exit status, service status |
| W03 | Migrator exits 0; API readiness HTTP 200 | Service and HTTP status |
| W04 | All published ports use 127.0.0.1 only | Sanitized port list |
| W05 | Root signs into Admin, provisions independent workspace, denied in Dashboard | Redacted result |
| W06 | Vehicle, trip and expense persist; other tenant cannot access them | Synthetic IDs, outcomes |
| W07 | Arabic RTL and English desktop/360px UI, no horizontal overflow | Masked synthetic screenshots |
| W08 | Private file authorization and local Mailpit reset work | Redacted result; no reset URLs |
| W09 | Stop/resume with NoBuild preserves configuration and records | Equality boolean and record outcomes |
| W10 | Unsafe inherited bind override rejected without startup or changes | Exit status and service status |
| W11 | Isolated multi-database, RustFS and Valkey recovery with repeated migration | Independent recovery evidence |

Mark every check PASS, FAIL or NOT RUN; any required FAIL/NOT RUN keeps the gate open.

## W09 persistence / استمرارية البيانات

After W05–W08, from the project root:

```powershell
$before = (Get-FileHash -LiteralPath deploy/docker/.env -Algorithm SHA256).Hash
Push-Location deploy/docker
try {
    docker compose stop
    if ($LASTEXITCODE -ne 0) { throw 'Stop failed' }
} finally { Pop-Location }
.\run-local.cmd -NoBuild
if ($LASTEXITCODE -ne 0) { throw 'Resume failed' }
if ((Get-FileHash -LiteralPath deploy/docker/.env -Algorithm SHA256).Hash -ne $before) {
    throw 'Configuration changed'
}
'Configuration unchanged; verify persisted records and readiness'
```

For W10, use only an isolated disposable host, disconnected from untrusted networks. Stop its services first with docker compose stop in deploy/docker. Temporarily set process-scoped GHAYL_BIND_HOST to 0.0.0.0, invoke run-local.cmd -NoBuild, require a nonzero exit and no running services, then restore the original environment in a finally block. If services unexpectedly start, immediately restore the environment and stop them, recording FAIL. Check configuration equality again. Do not delete volumes.

For W11, use the [operations guide](OPERATIONS.md) and an isolated recovery environment with synthetic data and a second physical PostgreSQL database. The Linux CI script is not validated on Windows; never point it at an existing installation. If recovery cannot be exercised on a compatible isolated target, mark NOT RUN.

## Evidence limits / حدود الإثبات

Record UTC date, exact candidate and all W01–W11 statuses. Keep credentials, .env, raw Compose config, access tokens, reset links and raw logs private. Record configuration equality only, never the hash of the secret file. No production data, public release or actual Windows acceptance is claimed. Final main, production TLS/SMTP, external tenant databases, target hosting and enforced branch protection remain separate gates.
