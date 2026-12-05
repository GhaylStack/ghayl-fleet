## Before deploying

The sample regions and infrastructure files are reference inputs. Select your own region, state backend and private image registry before applying Terraform. This repository has no image-publishing workflow. No AWS deployment or public publication has been performed for Fleet. Existing installations must retain their resources unless deliberately migrating.

# Ghayl Fleet AWS reference

Inherited Terraform reference for Ghayl Fleet on AWS. This path has not been deployed or accepted for Fleet; review every environment setting before use. Composes the
shared modules in `../../modules`.

What it provisions:

- **API** — ECS Fargate service behind an ALB (+ WAF, RDS PostgreSQL, ElastiCache Redis, app S3 bucket).
- **DbMigrator** — a one-shot ECS Fargate task definition (`modules/ecs_task`, no service). The deploy scripts run it with `aws ecs run-task` after `apply` and wait for exit 0. Command is per-environment: dev runs `apply --seed`, prod runs `apply` (migrate only).
- **Dashboard SPA** (`clients/dashboard`) — private S3 + CloudFront (OAC), tenant-facing.
- **Admin SPA** (`clients/admin`) — private S3 + CloudFront (OAC), operator-facing.

The two React SPAs replace the old server-rendered Blazor service. Terraform owns
each SPA's `config.json` so the API/dashboard URLs are wired without rebuilding.

## Layout

- `app_stack/` — the root config (provider, backend, composition, variables, outputs). Run Terraform from here.
- `envs/<env>/<region>/` — per-environment `backend.hcl` + `terraform.tfvars`, at the app root (referenced from `app_stack/` as `../envs/...`).

> The previous two-layer `shared/` → `app_stack/` indirection was collapsed into
> this single root. Migrating an existing deployment? Re-init `app_stack/` against
> the same backend key; resource addresses lose the `module.app.` prefix, so run
> `terraform state mv module.app.module.network module.network` (etc.) once, or
> `terraform plan` and reconcile with `moved {}` blocks.

## One-command deploy

Provisions infra **and** publishes the API image + both SPAs in a single step
(`deploy.sh` for bash/CI/macOS/Linux, `deploy.ps1` for Windows):

The region is **required** — these scripts never assume one. Pass it as the
2nd positional arg (bash) or `-Region` (PowerShell); omit it and they prompt.

```bash
# bash
./deploy.sh dev us-east-1                       # use the image tag from tfvars; dev auto-seeds (apply --seed)
./deploy.sh dev ap-south-1 --seed-demo           # also seed acme/globex demo tenants
./deploy.sh prod us-east-1 --build-api --registry YOUR_PRIVATE_REGISTRY   # also build+push the API + migrator images at the current git SHA
```

```powershell
# PowerShell
./deploy.ps1 -Environment dev -Region us-east-1
./deploy.ps1 -Environment dev -Region ap-south-1 -SeedDemo
./deploy.ps1 -Environment prod -Region us-east-1 -BuildApi -Registry YOUR_PRIVATE_REGISTRY
```

The script: `terraform init` + `apply` → (optional) build & push the API +
migrator containers → **run the DbMigrator task and wait for exit 0** →
`npm run build` each SPA → `aws s3 sync` to its bucket → CloudFront invalidation.
Requires Terraform >= 1.15.4, the AWS CLI (configured), `jq`, and Node;
`--build-api` additionally needs the .NET SDK + a registry login. State backend
is bootstrapped once via `../../bootstrap`.

**Migration flags:** `--skip-migrate` / `-SkipMigrate` skips the migrator run;
`--seed-demo` / `-SeedDemo` runs the migrator's `seed-demo` verb after migrating.
Both images must exist at the configured immutable tag and be accessible to the task execution identity. Keep images private during acceptance. Private-registry authentication is environment-specific and must be configured and tested; this reference does not establish private GHCR pull support. The repository CI validates source and never publishes images.

## Manual Terraform (if you prefer)

```bash
cd deploy/terraform/apps/starter/app_stack
terraform init  -backend-config=../envs/dev/us-east-1/backend.hcl
terraform apply -var-file=../envs/dev/us-east-1/terraform.tfvars
```

Publishing an SPA build by hand (note `--exclude config.json` — Terraform owns
the runtime config so the API/dashboard URLs stay authoritative):

```bash
aws s3 sync clients/dashboard/dist "s3://$(terraform output -json dashboard_site | jq -r .bucket_name)" --delete --exclude config.json
aws cloudfront create-invalidation --distribution-id "$(terraform output -json dashboard_site | jq -r .cloudfront_distribution_id)" --paths '/*'
```

## Database and cache engine defaults

New installations request PostgreSQL 18.7 on RDS and Valkey 9.1 on ElastiCache. Confirm their availability for the target region and instance class. For an existing deployment set db_engine_version and redis_engine_version explicitly to the installed releases before planning. Changing engine major versions needs a tested backup and a separate maintenance window. RDS major upgrades remain disabled by default. Creating these optional AWS resources incurs cloud charges.
