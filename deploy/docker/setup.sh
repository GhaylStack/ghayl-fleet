#!/bin/sh
# Prepare a local evaluation. No containers or volumes are changed by this script.
set +x
set -eu

usage() {
    cat <<'USAGE'
Usage: sh deploy/docker/setup.sh [--non-interactive]

Prepare HTTP localhost settings and unique credentials in deploy/docker/.env.
An existing .env is validated without being changed. Docker with the Compose
plugin must already be installed and running in Linux-container mode.

  --non-interactive  Run without prompts, suitable for CI.
  -h, --help         Show this help.

This command only prepares configuration. Start the application separately:
  cd deploy/docker
  docker compose up -d --build
USAGE
}

fail() {
    printf '[Fleet] ERROR: %s\n' "$*" >&2
    exit 1
}

for fleet_arg in "$@"; do
    case "$fleet_arg" in
        --non-interactive) ;;
        -h|--help) usage; exit 0 ;;
        *) usage >&2; fail "Unknown option: $fleet_arg" ;;
    esac
done

fleet_dir=$(CDPATH= cd -P "$(dirname "$0")" && pwd)
fleet_env="$fleet_dir/.env"
fleet_template="$fleet_dir/.env.example"
fleet_compose="$fleet_dir/docker-compose.yml"
fleet_temporary=
fleet_created=false

cleanup() {
    if [ -n "$fleet_temporary" ] && [ -d "$fleet_temporary" ]; then
        rm -rf "$fleet_temporary"
    fi
}
trap cleanup 0
trap 'exit 130' INT
trap 'exit 143' TERM
trap 'exit 129' HUP

[ -r "$fleet_template" ] || fail "Missing .env.example beside this script. Extract the complete repository first."
[ -r "$fleet_compose" ] || fail "Missing docker-compose.yml beside this script. Extract the complete repository first."
command -v docker >/dev/null 2>&1 || fail "Docker is not installed or is not on PATH. Install Docker Desktop, or Docker Engine with the Compose plugin, then run setup again."
docker compose version >/dev/null 2>&1 || fail "The Docker Compose plugin is unavailable. Install/enable 'docker compose'; the legacy docker-compose command is not used."
fleet_os=$(docker info --format '{{.OSType}}' 2>/dev/null) || fail "Docker is not reachable. Start Docker Desktop/the Docker service and check that 'docker info' works for your account."
[ "$fleet_os" = linux ] || fail "Fleet requires Linux containers. Switch Docker Desktop to Linux-container mode and run setup again."

printf '[Fleet] Preparing local evaluation settings; no services will be started.\n'
umask 077

if [ -e "$fleet_env" ] || [ -L "$fleet_env" ]; then
    [ -f "$fleet_env" ] && [ -r "$fleet_env" ] || fail "The existing .env must be a readable regular file. It has not been changed."
    printf '[Fleet] Existing .env preserved; checking its Compose configuration.\n'
else
    # A missing configuration must not silently replace the credentials for an
    # existing installation. An explicitly exported CI project name is honored.
    fleet_project=${COMPOSE_PROJECT_NAME:-ghaylfleet-local}
    fleet_volumes=$(docker volume ls --filter "label=com.docker.compose.project=$fleet_project" --format '{{.Name}}' 2>/dev/null) || fail "Cannot inspect Docker volumes. Check Docker access before generating configuration."
    fleet_containers=$(docker ps -a --filter "label=com.docker.compose.project=$fleet_project" --format '{{.ID}}' 2>/dev/null) || fail "Cannot inspect Docker containers. Check Docker access before generating configuration."
    if [ -n "$fleet_volumes" ] || [ -n "$fleet_containers" ]; then
        fail "An installation already exists for project '$fleet_project', but .env is missing. Restore its original .env; setup will not replace credentials or remove data. For an independent evaluation, select a new COMPOSE_PROJECT_NAME and unused ports."
    fi

    [ -r /dev/urandom ] || fail "The operating-system random source /dev/urandom is unavailable. No configuration was generated."
    command -v od >/dev/null 2>&1 || fail "The standard 'od' utility is required to read the operating-system random source."
    command -v awk >/dev/null 2>&1 || fail "The standard 'awk' utility is required to read .env.example."
    command -v mktemp >/dev/null 2>&1 || fail "The standard 'mktemp' utility is required to prepare configuration safely."

    random_hex() {
        fleet_random=$(LC_ALL=C od -An -N "$1" -tx1 /dev/urandom | tr -d '[:space:]')
        [ "${#fleet_random}" -eq "$(( $1 * 2 ))" ] || fail "The operating-system random source returned an incomplete value."
        case "$fleet_random" in
            *[!0123456789abcdef]*) fail "The operating-system random source returned an invalid value." ;;
        esac
        printf '%s' "$fleet_random"
    }

    # The private temporary directory is on the same filesystem so the final
    # hard link creates .env atomically and fails if another process created it.
    fleet_temporary=$(mktemp -d "$fleet_dir/.fleet-setup.XXXXXX") || fail "Cannot create a private temporary directory beside the Compose file."
    fleet_overrides="$fleet_temporary/.env.overrides.local"
    fleet_candidate="$fleet_temporary/.env"
    fleet_jwt=$(random_hex 48)
    fleet_admin_password=$(random_hex 32)
    fleet_jobs_username=$(random_hex 6)
    fleet_jobs_password=$(random_hex 32)
    fleet_postgres_password=$(random_hex 32)
    fleet_redis_password=$(random_hex 32)
    fleet_storage_access=$(random_hex 10)
    fleet_storage_secret=$(random_hex 20)
    {
        printf '%s\n' \
            'GHAYL_API_URL=http://localhost:8080' \
            'GHAYL_ADMIN_URL=http://localhost:8081' \
            'GHAYL_DASHBOARD_URL=http://localhost:8082' \
            'GHAYL_S3_PUBLIC_URL=http://localhost:9000' \
            'GHAYL_DEFAULT_TENANT=root' \
            'GHAYL_BIND_HOST=127.0.0.1' \
            'GHAYL_API_PORT=8080' \
            'GHAYL_ADMIN_PORT=8081' \
            'GHAYL_DASHBOARD_PORT=8082' \
            'GHAYL_S3_PORT=9000' \
            'GHAYL_MAILPIT_PORT=8025' \
            'COMPOSE_PROFILES=mail-catcher' \
            'GHAYL_SMTP_HOST=mailpit' \
            'GHAYL_SMTP_PORT=1025' \
            'GHAYL_SMTP_SECURITY=None' \
            'GHAYL_SMTP_USERNAME=' \
            'GHAYL_SMTP_PASSWORD=' \
            'GHAYL_MAIL_FROM=no-reply@ghaylfleet'
        printf 'JWT_SIGNING_KEY=%s\n' "$fleet_jwt"
        printf 'SEED_ADMIN_PASSWORD=F1a-%s\n' "$fleet_admin_password"
        printf 'HANGFIRE_USERNAME=fleet-%s\n' "$fleet_jobs_username"
        printf 'HANGFIRE_PASSWORD=F1a-%s\n' "$fleet_jobs_password"
        printf 'POSTGRES_PASSWORD=%s\n' "$fleet_postgres_password"
        printf 'REDIS_PASSWORD=%s\n' "$fleet_redis_password"
        printf 'RUSTFS_ACCESS_KEY=%s\n' "$fleet_storage_access"
        printf 'RUSTFS_SECRET_KEY=%s\n' "$fleet_storage_secret"
    } > "$fleet_overrides"

    {
        printf '%s\n' \
            '# Ghayl Fleet local evaluation: HTTP on this computer.' \
            '# Generated from .env.example. Keep this file private and with your data.' \
            '# Setup never replaces this file. Production guidance: docs/OPERATIONS.md.'
        awk '
            NR == FNR {
                separator = index($0, "=")
                overrides[substr($0, 1, separator - 1)] = substr($0, separator + 1)
                next
            }
            /^[A-Za-z_][A-Za-z0-9_]*=/ {
                sub(/\r$/, "")
                separator = index($0, "=")
                key = substr($0, 1, separator - 1)
                seen[key]++
                if (seen[key] > 1) {
                    print "Duplicate variable in .env.example: " key > "/dev/stderr"
                    failed = 1
                }
                print key in overrides ? key "=" overrides[key] : $0
            }
            END {
                for (key in overrides) {
                    if (!(key in seen)) {
                        print "Required local variable missing from .env.example: " key > "/dev/stderr"
                        failed = 1
                    }
                }
                exit failed
            }
        ' "$fleet_overrides" "$fleet_template"
    } > "$fleet_candidate" || fail "The configuration template could not be processed. No .env was created."

    # Suppress Compose diagnostics here because an invalid dotenv value can
    # appear in its error text. Only the configuration keys are shown above.
    docker compose --project-directory "$fleet_dir" --env-file "$fleet_candidate" -f "$fleet_compose" config --quiet >/dev/null 2>&1 || fail "Compose rejected the generated configuration. Check that .env.example and docker-compose.yml belong to the same version. No .env was created."
    ln "$fleet_candidate" "$fleet_env" 2>/dev/null || fail "Could not create .env exclusively. An existing file has not been overwritten; check permissions or rerun setup to validate it."
    fleet_created=true
fi

docker compose --project-directory "$fleet_dir" --env-file "$fleet_env" -f "$fleet_compose" config --quiet >/dev/null 2>&1 || fail "Compose configuration is invalid. .env was preserved. Check its required settings, URLs and ports against .env.example; run 'docker compose config --quiet' from deploy/docker locally for details."

printf '[Fleet] Configuration validated. Credentials were not printed.\n'
if [ "$fleet_created" = true ]; then
    printf '[Fleet] Created deploy/docker/.env with owner-only permissions and unique credentials.\n'
    printf 'Admin:     http://localhost:8081\nDashboard: http://localhost:8082\nMail inbox: http://localhost:8025\n'
else
    printf '[Fleet] Use the service URLs and credentials already configured in .env.\n'
fi
printf '%s\n' \
    '' \
    'Next: from deploy/docker, run docker compose up -d --build' \
    'Then: docker compose ps -a' \
    'Admin sign-in: tenant root, email admin@root.com.' \
    'Open .env in your local editor for SEED_ADMIN_PASSWORD; do not share this file.' \
    'Create a workspace in Admin before signing into Dashboard with its administrator.' \
    'Guide (Arabic / English): docs/FIRST-RUN.md'
