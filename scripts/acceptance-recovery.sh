#!/usr/bin/env bash
# Restore a disposable acceptance installation into a unique project and fresh volumes.
# Only sanitized JSON is retained. Backups, credentials and raw logs are private and
# removed at exit. The source project is restarted, never removed by this script.
set -euo pipefail
SCRIPT_DIRECTORY="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
exec python3 - "$SCRIPT_DIRECTORY" "$@" <<'PY'
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import importlib.util
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import signal
import socket
import subprocess
import sys
import tempfile


SCRIPT_DIRECTORY = Path(sys.argv.pop(1))
sys.path.insert(0, str(SCRIPT_DIRECTORY))
from backup_integrity import inventory

spec = importlib.util.spec_from_file_location("installed_acceptance", SCRIPT_DIRECTORY / "acceptance-installed-api.py")
installed = importlib.util.module_from_spec(spec)
spec.loader.exec_module(installed)


class RecoveryFailure(RuntimeError):
    """Diagnostics contain only step labels, never command output or secrets."""


def parse_environment(path: Path) -> dict[str, str]:
    # The installer writes ordinary KEY=value dotenv records. Do not source or eval
    # this file: values are data, never shell code. Refuse expansion syntax rather
    # than silently restoring a different password from an ambiguous hand-edit.
    values = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        if line.startswith("export "):
            line = line[7:].lstrip()
        key, separator, value = line.partition("=")
        key = key.strip()
        value = value.strip()
        if not separator or not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", key):
            raise RecoveryFailure("Acceptance environment file contains an unsupported record")
        if value.startswith("'") and value.endswith("'"):
            value = value[1:-1]
        elif value.startswith('"') and value.endswith('"'):
            value = json.loads(value)
        elif "$" in value or " #" in value:
            raise RecoveryFailure("Acceptance environment values must not require interpolation")
        if "\n" in value or "\r" in value or "\x00" in value:
            raise RecoveryFailure("Acceptance environment values must fit one line")
        values[key] = value
    return values


def allocate_ports(count: int) -> list[int]:
    # Hold every socket until the complete set is selected so no port is duplicated.
    sockets = []
    try:
        for _ in range(count):
            probe = socket.socket()
            probe.bind(("127.0.0.1", 0))
            sockets.append(probe)
        return [probe.getsockname()[1] for probe in sockets]
    finally:
        for probe in sockets:
            probe.close()


class Recovery:
    def __init__(self, args):
        self.args = args
        self.source_project = args.source_project
        self.source_env_path = Path(args.source_env).resolve()
        self.compose_path = Path(args.compose_file).resolve()
        self.state_path = Path(args.state_file).resolve()
        self.evidence_path = Path(args.evidence).resolve()
        if not re.fullmatch(r"fleet-acceptance-[a-z0-9][a-z0-9_-]*", self.source_project):
            raise RecoveryFailure("Source project must use the fleet-acceptance- prefix")
        self.source_values = parse_environment(self.source_env_path)
        if self.source_values.get("FLEET_ACCEPTANCE_DISPOSABLE") != "1":
            raise RecoveryFailure("Source environment must declare FLEET_ACCEPTANCE_DISPOSABLE=1")
        if self.evidence_path in {self.source_env_path, self.state_path, self.compose_path}:
            raise RecoveryFailure("Recovery evidence cannot overwrite source configuration or private state")
        installed.read_private(self.state_path)
        self.restore_project = self.source_project + "-recovery-" + secrets.token_hex(6)
        self.work = Path(tempfile.mkdtemp(prefix="fleet-recovery-"))
        os.chmod(self.work, 0o700)
        self.log = (self.work / "private.log").open("ab")
        self.checks = []
        self.details = {}
        self.source_stopped = False
        self.restore_created = False
        self.restore_env_path = self.work / "restore.env"
        self.override_path = self.work / "restore-images.json"
        self.restore_values = {}
        self.restore_volumes = {}
        self.databases = []
        self.probe_database = "fleet_recovery_probe_" + secrets.token_hex(6)
        self.probe_created = False

    def step(self, label: str):
        self.checks.append(label)
        print("PASS " + label, flush=True)

    def run(self, command: list[str], label: str, *, env=None, capture=False, source=None, destination=None,
            timeout=300, allow_failure=False, cwd=None):
        try:
            result = subprocess.run(command, env=env, cwd=cwd, stdin=source,
                stdout=(destination if destination is not None else subprocess.PIPE if capture else self.log),
                stderr=self.log, timeout=timeout, check=False)
        except (OSError, subprocess.TimeoutExpired) as error:
            raise RecoveryFailure(label + " (" + type(error).__name__ + ")") from None
        if result.returncode and not allow_failure:
            raise RecoveryFailure(label + " failed with exit code " + str(result.returncode))
        return result

    def compose(self, *, restored=False):
        project = self.restore_project if restored else self.source_project
        env_file = self.restore_env_path if restored else self.source_env_path
        command = ["docker", "compose", "--project-name", project, "--env-file", str(env_file),
                   "--file", str(self.compose_path)]
        if restored:
            command += ["--file", str(self.override_path)]
        values = self.restore_values if restored else self.source_values
        environment = {**os.environ, **values, "COMPOSE_PROJECT_NAME": project}
        return command, environment

    def dc(self, arguments, label, *, restored=False, **kwargs):
        command, environment = self.compose(restored=restored)
        # Match the documented install directory for file-backed security options
        # such as chromium-seccomp.json, regardless of the caller's directory.
        return self.run(command + arguments, label, env=environment, cwd=self.compose_path.parent, **kwargs)

    def inspect_volume(self, name, *, required=True):
        result = self.run(["docker", "volume", "inspect", name], "Inspect acceptance volume",
                          capture=True, allow_failure=not required)
        return json.loads(result.stdout)[0] if result.returncode == 0 else None

    def database_names(self, *, restored=False):
        # The acceptance PostgreSQL container is exclusively owned by this
        # disposable Compose project. Back up EVERY non-template database, not
        # merely the default catalog DB. Separate external database servers
        # remain an independent operator acceptance gate.
        sql = ("SELECT datname FROM pg_database WHERE datallowconn "
               "AND NOT datistemplate AND datname <> 'postgres' ORDER BY datname")
        result = self.dc(["exec", "-T", "postgres", "sh", "-ec",
            'export PGPASSWORD="$POSTGRES_PASSWORD"; exec psql -X -qAt -v ON_ERROR_STOP=1 '
            '-U ghaylfleet -d ghaylfleet-db -c "$1"',
            "fleet-database-enumeration", sql],
            "Enumerate application databases", restored=restored, capture=True)
        names = result.stdout.decode("utf-8").splitlines()
        if ("ghaylfleet-db" not in names or len(names) != len(set(names))
                or any(not name or chr(0) in name or chr(10) in name for name in names)):
            raise RecoveryFailure("Application database inventory is inconsistent")
        return names

    def create_secondary_probe(self):
        # A second physical database makes the backup/restore test substantive.
        # Its synthetic row is never registered as a product tenant or user.
        self.dc(["exec", "-T", "postgres", "sh", "-ec",
            'export PGPASSWORD="$POSTGRES_PASSWORD"; exec createdb -U ghaylfleet '
            '--template=template0 "$1"',
            "fleet-probe-creation", self.probe_database],
            "Create disposable secondary recovery-probe database")
        self.probe_created = True
        sql = ("CREATE TABLE fleet_recovery_probe(marker text PRIMARY KEY); "
               "INSERT INTO fleet_recovery_probe VALUES ('synthetic-fleet-recovery');")
        self.dc(["exec", "-T", "postgres", "sh", "-ec",
            'export PGPASSWORD="$POSTGRES_PASSWORD"; exec psql -X -v ON_ERROR_STOP=1 '
            '-U ghaylfleet -d "$1" -c "$2"',
            "fleet-probe-creation", self.probe_database, sql],
            "Write synthetic secondary database recovery marker")
        self.step("Disposable second PostgreSQL database contains a synthetic recovery marker")

    def verify_secondary_probe(self, *, restored=False):
        sql = "SELECT marker FROM fleet_recovery_probe"
        result = self.dc(["exec", "-T", "postgres", "sh", "-ec",
            'export PGPASSWORD="$POSTGRES_PASSWORD"; exec psql -X -qAt -v ON_ERROR_STOP=1 '
            '-U ghaylfleet -d "$1" -c "$2"',
            "fleet-probe-verification", self.probe_database, sql],
            "Verify independent PostgreSQL database restoration",
            restored=restored, capture=True)
        if result.stdout.decode("utf-8").strip() != "synthetic-fleet-recovery":
            raise RecoveryFailure("Secondary database marker did not survive recovery")

    def api_check(self, phase, *, restored=False):
        values = self.restore_values if restored else self.source_values
        state = self.work / "restore-state.json" if restored else self.state_path
        output = self.work / ("restored-" if restored else "source-") / (phase + ".json")
        command = [sys.executable, str(SCRIPT_DIRECTORY / "acceptance-installed-api.py"),
            "--phase", phase, "--base-url", values["GHAYL_API_URL"],
            "--frontend-origin", values["GHAYL_DASHBOARD_URL"],
            "--mailpit-url", "http://127.0.0.1:" + values.get("GHAYL_MAILPIT_PORT", "8025"),
            "--state-file", str(state), "--evidence", str(output), "--timeout", str(self.args.timeout)]
        environment = {**os.environ, "SEED_ADMIN_PASSWORD": values["SEED_ADMIN_PASSWORD"]}
        # Preserve the source password value rather than an unrelated inherited path.
        environment.pop("FLEET_ACCEPTANCE_ROOT_PASSWORD_FILE", None)
        result = self.run(command, "Installed API " + phase + " verification", env=environment,
                          timeout=self.args.timeout + 240, allow_failure=True)
        if output.exists():
            evidence = json.loads(output.read_text(encoding="utf-8"))
            self.details[("restored-" if restored else "source-") + phase] = evidence
        if result.returncode:
            raise RecoveryFailure("Installed API " + phase + " verification failed; see sanitized nested evidence")

    def prepare(self):
        result = self.dc(["config", "--format", "json"], "Resolve source Compose configuration", capture=True)
        config = json.loads(result.stdout)
        if config.get("name") != self.source_project:
            raise RecoveryFailure("Resolved source project does not match the acceptance project")
        api_environment = config["services"]["api"]["environment"]
        if api_environment.get("DOTNET_ENVIRONMENT") != "Production":
            raise RecoveryFailure("Recovery acceptance requires the actual Production installation")
        if api_environment.get("MailOptions__Smtp__Host") != "mailpit":
            raise RecoveryFailure("Acceptance SMTP must target the local Mailpit service")
        for name in ("GHAYL_API_URL", "GHAYL_ADMIN_URL", "GHAYL_DASHBOARD_URL", "GHAYL_S3_PUBLIC_URL"):
            installed.local_origin(self.source_values[name], name)
        # A target using a named external volume could overwrite another installation.
        self.source_volumes = {}
        if set(config.get("volumes", {})) != {"pg18_alpine_data", "redis_data", "rustfs_data"}:
            raise RecoveryFailure("Acceptance recovery needs a review before handling additional persistent volumes")
        for key in ("pg18_alpine_data", "redis_data", "rustfs_data"):
            volume = config["volumes"][key]
            name = volume.get("name", "")
            if volume.get("external") or name != self.source_project + "_" + key:
                raise RecoveryFailure("Source data volumes must be owned by the disposable acceptance project")
            info = self.inspect_volume(name)
            labels = info.get("Labels") or {}
            if labels.get("com.docker.compose.project") != self.source_project:
                raise RecoveryFailure("Source volume ownership label does not match the acceptance project")
            self.source_volumes[key] = name
        for service in ("api", "postgres", "redis", "rustfs"):
            ids = self.dc(["ps", "--quiet", service], "Check source service", capture=True).stdout.decode().split()
            if len(ids) != 1:
                raise RecoveryFailure("Exactly one running instance of each source data service is required")
        self.step("Source is a disposable Production project with private volumes and local SMTP")
        self.api_check("verify")
        self.step("Source operational records, credentials and object bytes verified before backup")
        self.create_secondary_probe()
        images = {}
        for service, definition in config["services"].items():
            if not definition.get("image"):
                raise RecoveryFailure("Every acceptance Compose service needs an explicit image")
            images[service] = {"image": definition["image"]}
        self.helper_image = images["postgres"]["image"]
        self.override_path.write_text(json.dumps({"services": images}), encoding="utf-8")
        ports = allocate_ports(5)
        self.restore_values = {**self.source_values,
            "COMPOSE_PROJECT_NAME": self.restore_project, "GHAYL_BIND_HOST": "127.0.0.1",
            "GHAYL_API_PORT": str(ports[0]), "GHAYL_ADMIN_PORT": str(ports[1]),
            "GHAYL_DASHBOARD_PORT": str(ports[2]), "GHAYL_S3_PORT": str(ports[3]), "GHAYL_MAILPIT_PORT": str(ports[4]),
            "GHAYL_API_URL": f"http://127.0.0.1:{ports[0]}", "GHAYL_ADMIN_URL": f"http://127.0.0.1:{ports[1]}",
            "GHAYL_DASHBOARD_URL": f"http://127.0.0.1:{ports[2]}", "GHAYL_S3_PUBLIC_URL": f"http://127.0.0.1:{ports[3]}",
            "COMPOSE_PROFILES": "mail-catcher", "GHAYL_SMTP_HOST": "mailpit", "GHAYL_SMTP_PORT": "1025",
        }
        # Single quotes disable Compose interpolation. Values with single quotes are
        # not emitted: the supplied installer generates URL-safe random secrets.
        if any("'" in value for value in self.restore_values.values()):
            raise RecoveryFailure("Generated acceptance values must not contain single quotes")
        self.restore_env_path.write_text("\n".join(key + "='" + value + "'" for key, value in self.restore_values.items()) + "\n", encoding="utf-8")
        os.chmod(self.restore_env_path, 0o600)
        result = self.dc(["config", "--format", "json"], "Resolve isolated restore configuration", restored=True, capture=True)
        restored_config = json.loads(result.stdout)
        if restored_config.get("name") != self.restore_project:
            raise RecoveryFailure("Restore project name did not resolve to the generated isolated project")
        if set(restored_config.get("volumes", {})) != set(self.source_volumes):
            raise RecoveryFailure("Restore configuration introduces unreviewed persistent volumes")
        for key in self.source_volumes:
            volume = restored_config["volumes"][key]
            name = volume.get("name", "")
            if volume.get("external") or name != self.restore_project + "_" + key or self.inspect_volume(name, required=False):
                raise RecoveryFailure("Restore requires fresh nonexternal volumes with the generated project prefix")
            self.restore_volumes[key] = name
        existing = self.run(["docker", "ps", "-aq", "--filter", "label=com.docker.compose.project=" + self.restore_project],
                            "Check isolated restore project", capture=True)
        if existing.stdout.strip():
            raise RecoveryFailure("Generated restore project unexpectedly already exists")
        shutil.copyfile(self.state_path, self.work / "restore-state.json")
        os.chmod(self.work / "restore-state.json", 0o600)
        self.step("Restore uses the same built images and credentials with a fresh project, volumes and ports")

    def backup(self):
        self.source_stopped = True  # Even a partial stop must be repaired on exit.
        self.dc(["stop", "--timeout", "30", "api"], "Quiesce source API")
        self.databases = self.database_names()
        if self.probe_database not in self.databases:
            raise RecoveryFailure("Secondary database was omitted from the backup inventory")
        for index, database in enumerate(self.databases):
            dump_path = self.work / ("database-" + str(index) + ".dump")
            with dump_path.open("wb") as dump:
                self.dc(["exec", "-T", "postgres", "sh", "-ec",
                    'export PGPASSWORD="$POSTGRES_PASSWORD"; exec pg_dump '
                    '--format=custom --no-owner --no-privileges -U ghaylfleet -d "$1"',
                    "fleet-backup", database],
                    "Create isolated PostgreSQL logical backup", destination=dump)
            if dump_path.stat().st_size < 50:
                raise RecoveryFailure("PostgreSQL logical dump is unexpectedly empty")
        self.step("Logical backups cover all " + str(len(self.databases)) +
                  " local application databases, including the second physical database")
        prefix = self.source_values.get("GHAYL_REDIS_KEY_PREFIX", "").rstrip(":")
        key = (prefix + ":" if prefix else "") + "DataProtection-Keys"
        result = self.dc(["exec", "-T", "-e", "FLEET_DP_KEY=" + key, "redis", "sh", "-ec",
            'exec valkey-cli --no-auth-warning -a "$REDIS_PASSWORD" LLEN "$FLEET_DP_KEY"'],
            "Verify Data Protection key ring", capture=True)
        if not result.stdout.decode().strip().isdigit() or int(result.stdout) < 1:
            raise RecoveryFailure("Source Valkey does not contain the expected Data Protection key ring")
        result = self.dc(["exec", "-T", "redis", "sh", "-ec",
            'exec valkey-cli --no-auth-warning -a "$REDIS_PASSWORD" SAVE'], "Flush Valkey persistence", capture=True)
        if result.stdout.decode().strip() != "OK":
            raise RecoveryFailure("Valkey did not confirm its persistence snapshot")
        self.dc(["stop", "--timeout", "30", "redis", "rustfs"], "Quiesce Valkey and object store")
        for key in ("redis_data", "rustfs_data"):
            with (self.work / (key + ".tar")).open("wb") as archive:
                self.run(["docker", "run", "--rm", "--network", "none", "--user", "0:0",
                    "--mount", "type=volume,source=" + self.source_volumes[key] + ",target=/backup,readonly",
                    "--entrypoint", "sh", self.helper_image, "-ec", "cd /backup; exec tar -cpf - ."],
                    "Back up " + key, destination=archive)
            if (self.work / (key + ".tar")).stat().st_size == 0:
                raise RecoveryFailure("Persistent volume backup is empty")
        self.step("Stopped object-store and Valkey volumes backed up, including Data Protection keys")
        self.backup_inventory = inventory(self.backup_files())
        self.resume_source()

    def backup_files(self):
        files = {"configuration": self.source_env_path}
        for index in range(len(self.databases)):
            name = f"database-{index}.dump"
            files[name] = self.work / name
        for name in ("redis_data.tar", "rustfs_data.tar"):
            files[name] = self.work / name
        return files

    def resume_source(self):
        if not self.source_stopped:
            return
        self.dc(["up", "-d", "--no-build", "--wait", "--wait-timeout", str(self.args.timeout), "redis", "rustfs"],
                "Resume source data services", timeout=self.args.timeout + 60)
        self.dc(["start", "api"], "Resume source API")
        self.api_check("verify")
        self.source_stopped = False
        self.step("Original installation resumed with its records and files intact")

    def restore(self):
        if inventory(self.backup_files()) != self.backup_inventory:
            raise RecoveryFailure("Backup bytes changed before restore")
        self.step("SHA-256 verified for every database dump, both volume archives and source configuration")
        self.restore_created = True  # Cleanup also covers a partially successful create.
        self.dc(["create", "--no-build", "postgres", "redis", "rustfs"], "Create fresh restore volumes", restored=True)
        for key, name in self.restore_volumes.items():
            info = self.inspect_volume(name)
            if (info.get("Labels") or {}).get("com.docker.compose.project") != self.restore_project:
                raise RecoveryFailure("Created restore volume is not owned by this recovery run")
        for key in ("redis_data", "rustfs_data"):
            with (self.work / (key + ".tar")).open("rb") as archive:
                self.run(["docker", "run", "--rm", "-i", "--network", "none", "--user", "0:0",
                    "--mount", "type=volume,source=" + self.restore_volumes[key] + ",target=/restore",
                    "--entrypoint", "sh", self.helper_image, "-ec", "cd /restore; exec tar -xpf -"],
                    "Restore " + key, source=archive)
        self.dc(["up", "-d", "--no-build", "--wait", "--wait-timeout", str(self.args.timeout),
                 "postgres", "redis", "rustfs", "mailpit"], "Start restored data services", restored=True,
                 timeout=self.args.timeout + 60)
        for index, database in enumerate(self.databases):
            if database != "ghaylfleet-db":
                self.dc(["exec", "-T", "postgres", "sh", "-ec",
                    'export PGPASSWORD="$POSTGRES_PASSWORD"; exec createdb '
                    '-h 127.0.0.1 -U ghaylfleet --template=template0 "$1"',
                    "fleet-db-restore", database],
                    "Create independent restored PostgreSQL database", restored=True)
            with (self.work / ("database-" + str(index) + ".dump")).open("rb") as dump:
                self.dc(["exec", "-T", "postgres", "sh", "-ec",
                    'export PGPASSWORD="$POSTGRES_PASSWORD"; exec pg_restore '
                    '--exit-on-error --no-owner --no-privileges -h 127.0.0.1 -U ghaylfleet -d "$1"',
                    "fleet-db-restore", database],
                    "Restore independent PostgreSQL database", restored=True, source=dump)
        if self.database_names(restored=True) != self.databases:
            raise RecoveryFailure("Recovered application database inventory differs from source")
        self.verify_secondary_probe(restored=True)
        self.step("All local application DBs and independent synthetic data restored with RustFS and Valkey")
        self.dc(["run", "--rm", "--no-deps", "migrator", "apply", "--seed"],
                "Migrate restored database", restored=True, timeout=self.args.timeout + 60)
        self.dc(["up", "-d", "--no-build", "api"], "Start restored Production API", restored=True,
                timeout=self.args.timeout + 120)
        self.api_check("recovery", restored=True)
        self.step("Restored tenant data, authentication, private/public bytes and pre-backup reset token verified")
        self.dc(["stop", "--timeout", "30", "api"], "Stop restored API for repeat migration", restored=True)
        self.dc(["run", "--rm", "--no-deps", "migrator", "apply", "--seed"],
                "Repeat current-version migrator", restored=True, timeout=self.args.timeout + 60)
        self.dc(["start", "api"], "Restart restored API", restored=True)
        self.api_check("verify", restored=True)
        self.verify_secondary_probe(restored=True)
        self.step("Current-version migrator is repeatable and restart preserves recovered records, credentials and files")

    def cleanup(self):
        failures = []
        try:
            self.resume_source()
        except (Exception, KeyboardInterrupt):
            failures.append("Could not confirm source installation resumed")
        if self.probe_created:
            try:
                # Restore the test source to its original DB inventory. Never
                # remove a non-synthetic database or another Compose project.
                self.dc(["exec", "-T", "postgres", "sh", "-ec",
                    'export PGPASSWORD="$POSTGRES_PASSWORD"; exec dropdb '
                    '-U ghaylfleet --if-exists "$1"',
                    "fleet-probe-cleanup", self.probe_database],
                    "Remove only acceptance-created secondary database")
                self.step("Synthetic secondary database removed from original installation")
            except (Exception, KeyboardInterrupt):
                failures.append("Could not remove the acceptance-created secondary database")
        if self.restore_created:
            try:
                # --project-name is unique and all persistent volume ownership was
                # checked before creation/restoration. Never call down on source.
                for name in self.restore_volumes.values():
                    info = self.inspect_volume(name, required=False)
                    if info is not None and (info.get("Labels") or {}).get("com.docker.compose.project") != self.restore_project:
                        raise RecoveryFailure("Refusing cleanup of a volume not owned by this recovery run")
                self.dc(["down", "--volumes", "--remove-orphans", "--timeout", "30"],
                        "Remove only owned restore project", restored=True)
                self.step("Only the generated recovery project and its volumes were removed")
            except (Exception, KeyboardInterrupt):
                failures.append("Could not remove generated recovery project")
        self.log.close()
        try:
            shutil.rmtree(self.work)
        except OSError:
            failures.append("Could not remove private temporary recovery files")
        return failures


def interrupted(signum, frame):
    raise KeyboardInterrupt


def main():
    parser = argparse.ArgumentParser(description="Back up a disposable installation and verify an isolated restore.")
    parser.add_argument("--source-project", required=True)
    parser.add_argument("--source-env", required=True)
    parser.add_argument("--compose-file", default=str(SCRIPT_DIRECTORY.parent / "deploy/docker/docker-compose.yml"))
    parser.add_argument("--state-file", required=True, help="Private installed-api state; never uploaded")
    parser.add_argument("--evidence", required=True, help="Sanitized recovery JSON")
    parser.add_argument("--timeout", type=int, default=180)
    args = parser.parse_args()
    os.umask(0o077)
    signal.signal(signal.SIGTERM, interrupted)
    recovery = None
    failure = None
    cleanup_failures = []
    try:
        recovery = Recovery(args)
        recovery.prepare()
        recovery.backup()
        recovery.restore()
    except (RecoveryFailure, installed.AcceptanceFailure) as error:
        failure = str(error)
    except (Exception, KeyboardInterrupt) as error:
        failure = type(error).__name__ + " during recovery acceptance"
    finally:
        if recovery is not None:
            # A second termination request must not interrupt owned-resource cleanup.
            signal.signal(signal.SIGTERM, signal.SIG_IGN)
            cleanup_failures = recovery.cleanup()
    if failure:
        print("FAIL " + failure, flush=True)
    for label in cleanup_failures:
        print("FAIL " + label, flush=True)
    evidence = {"completedAtUtc": datetime.now(timezone.utc).isoformat(),
        "passed": failure is None and not cleanup_failures,
        "checks": recovery.checks if recovery else [], "failure": failure,
        "cleanupFailures": cleanup_failures, "details": recovery.details if recovery else {},
        "scope": "All databases within the disposable PostgreSQL container, including a physical second-database sentinel, plus stopped RustFS and Valkey volumes; isolated restore and repeated current migrator. External tenant DB servers and prior-release upgrades remain untested."}
    destination = Path(args.evidence).resolve()
    if destination in {Path(args.source_env).resolve(), Path(args.state_file).resolve(), Path(args.compose_file).resolve()}:
        return 1
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(json.dumps(evidence, indent=2) + "\n", encoding="utf-8")
    return 0 if evidence["passed"] else 1


raise SystemExit(main())
PY
