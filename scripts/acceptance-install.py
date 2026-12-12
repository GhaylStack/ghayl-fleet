#!/usr/bin/env python3
"""Private CI helpers for the downloaded-source installation acceptance.

The user installer is deploy/docker/setup.sh (or setup.ps1); it does not
require Python. This helper only handles disposable acceptance evidence.
"""
from __future__ import annotations

import argparse
import http.client
import json
import os
from pathlib import Path
import re
import subprocess
import time
import urllib.error
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
ENV_FILE = ROOT / "deploy/docker/.env"
PRIVATE = ROOT / ".artifacts/installation-private"
EVIDENCE = ROOT / ".artifacts/installation-evidence"
COMPOSE = ["docker", "compose", "--env-file", str(ENV_FILE),
           "-f", str(ROOT / "deploy/docker/docker-compose.yml")]
SECRET_KEY = re.compile(r"PASSWORD|SECRET|SIGNING_KEY|ACCESS_KEY")


class InstallationFailure(RuntimeError):
    """Messages are fixed, nonsecret installation diagnostics."""


def env_values() -> dict[str, str]:
    values = {}
    for line in ENV_FILE.read_text().splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        key, value = line.split("=", 1)
        # setup emits plain, dotenv-safe ASCII. Never source/eval this file.
        values[key] = value.strip().strip("\"'")
    return values


def save(name: str, value: object) -> None:
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    (EVIDENCE / name).write_text(json.dumps(value, indent=2) + "\n")


def command(args: list[str], *, check: bool = True) -> subprocess.CompletedProcess:
    return subprocess.run(args, text=True, capture_output=True, check=check, timeout=60)


def prepare() -> None:
    project = os.environ.get("COMPOSE_PROJECT_NAME", "")
    if not re.fullmatch(r"fleet-acceptance-[a-z0-9-]+", project):
        raise InstallationFailure("A unique disposable acceptance Compose project is required")
    values = env_values()
    required = ["JWT_SIGNING_KEY", "SEED_ADMIN_PASSWORD", "POSTGRES_PASSWORD",
                "REDIS_PASSWORD", "RUSTFS_ACCESS_KEY", "RUSTFS_SECRET_KEY",
                "HANGFIRE_PASSWORD"]
    if any(not values.get(key) for key in required):
        raise InstallationFailure("The installer did not generate all required credentials")
    if len(set(values[key] for key in required)) != len(required):
        raise InstallationFailure("Generated credentials are not distinct")
    if values.get("GHAYL_BIND_HOST") != "127.0.0.1":
        raise InstallationFailure("Acceptance services must bind to loopback")
    if os.environ.get("GITHUB_ACTIONS") == "true":
        for key, value in values.items():
            if value and SECRET_KEY.search(key):
                # GitHub consumes mask commands before writing any subsequent logs.
                print("::add-mask::" + value, flush=True)
    PRIVATE.mkdir(parents=True, exist_ok=True, mode=0o700)
    password_file = PRIVATE / "root-password"
    password_file.write_text(values["SEED_ADMIN_PASSWORD"])
    password_file.chmod(0o600)
    with ENV_FILE.open("a") as stream:
        stream.write("\n# This installation belongs to the disposable acceptance runner.\n")
        stream.write("FLEET_ACCEPTANCE_DISPOSABLE=1\n")
    ENV_FILE.chmod(0o600)
    config = json.loads(command(COMPOSE + ["config", "--format", "json"]).stdout)
    for name in ("api", "migrator"):
        environment = config["services"][name]["environment"]
        if environment.get("DOTNET_ENVIRONMENT") != "Production":
            raise InstallationFailure("Acceptance must use the Production configuration")
        if str(environment.get("Seed__Demo", "")).lower() != "false":
            raise InstallationFailure("Demo seed must be explicitly disabled")
    for name in ("api", "admin", "dashboard", "rustfs", "mailpit"):
        for port in config["services"][name].get("ports", []):
            if port.get("host_ip") != "127.0.0.1":
                raise InstallationFailure("A published acceptance port is not loopback-only")
    if config["services"]["postgres"].get("ports") or config["services"]["redis"].get("ports"):
        raise InstallationFailure("Database or cache unexpectedly published")
    github_env = os.environ.get("GITHUB_ENV")
    if github_env:
        with Path(github_env).open("a") as stream:
            stream.write(f"FLEET_ACCEPTANCE_ROOT_PASSWORD_FILE={password_file}\n")
            stream.write(f"FLEET_ACCEPTANCE_API_URL={values['GHAYL_API_URL']}\n")
            stream.write(f"FLEET_ACCEPTANCE_ADMIN_URL={values['GHAYL_ADMIN_URL']}\n")
            stream.write(f"FLEET_ACCEPTANCE_DASHBOARD_URL={values['GHAYL_DASHBOARD_URL']}\n")
            stream.write(f"FLEET_ACCEPTANCE_ENV_FILE={ENV_FILE}\n")
    save("configuration.json", {"completed": True, "commit": os.environ.get("GITHUB_SHA"),
         "environment": "Production", "generatedDistinctCredentials": True,
         "loopbackOnly": True, "demoSeed": False, "compose": command(["docker", "compose", "version", "--short"]).stdout.strip(),
         "docker": command(["docker", "version", "--format", "{{.Server.Version}}"]).stdout.strip()})
    print("Generated configuration validated; credentials remain in private files.")


def fetch(url: str) -> tuple[int, bytes]:
    try:
        with urllib.request.urlopen(url, timeout=15) as response:
            return response.status, response.read()
    except urllib.error.HTTPError as error:
        return error.code, error.read()
    except (urllib.error.URLError, TimeoutError, OSError, http.client.HTTPException):
        return 0, b""


def ready() -> None:
    values = env_values()
    checks = [
        ("API live", values["GHAYL_API_URL"] + "/health/live"),
        ("API ready", values["GHAYL_API_URL"] + "/health/ready"),
        ("Admin", values["GHAYL_ADMIN_URL"] + "/"),
        ("Dashboard", values["GHAYL_DASHBOARD_URL"] + "/"),
        ("S3", values["GHAYL_S3_PUBLIC_URL"] + "/health"),
        ("Mailpit", "http://127.0.0.1:" + values.get("GHAYL_MAILPIT_PORT", "8025") + "/api/v1/messages"),
    ]
    evidence = {"completed": False, "commit": os.environ.get("GITHUB_SHA"), "checks": []}
    save("startup.json", evidence)
    for name, url in checks:
        deadline = time.monotonic() + 240
        status = 0
        while time.monotonic() < deadline:
            status, _ = fetch(url)
            if status == 200:
                break
            time.sleep(2)
        evidence["checks"].append({"name": name, "status": status, "passed": status == 200})
        save("startup.json", evidence)
        if status != 200:
            raise InstallationFailure(name + " did not become healthy")
        print(name + " reached HTTP 200")
    for surface in ("GHAYL_ADMIN_URL", "GHAYL_DASHBOARD_URL"):
        status, body = fetch(values[surface] + "/config.json")
        cfg = json.loads(body)
        if status != 200 or cfg.get("apiBase") != values["GHAYL_API_URL"] or cfg.get("demoMode", False):
            raise InstallationFailure("Invalid frontend runtime configuration")
    evidence["checks"].append({"name": "Runtime frontend URLs and demo disabled", "passed": True})
    evidence["completed"] = True
    save("startup.json", evidence)


def diagnostics() -> None:
    """Save allow-listed state and scrubbed error lines, never full container logs."""
    values = env_values() if ENV_FILE.exists() else {}
    secrets = [value for key, value in values.items() if SECRET_KEY.search(key) and value]

    def scrub(value: str) -> str:
        for secret in sorted(secrets, key=len, reverse=True):
            value = value.replace(secret, "[redacted]")
        value = re.sub(r"eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+", "[token redacted]", value)
        value = re.sub(r"(https?://[^\s?]+)\?[^\s]+", r"\1?[query redacted]", value)
        value = re.sub(r"(?i)(password|token|secret|authorization)([\"']?\s*[:=]\s*[\"']?)[^\s,;]+", r"\1\2[redacted]", value)
        return value

    result = command(COMPOSE + ["ps", "--all", "--format", "json"], check=False)
    text = result.stdout.strip()
    rows = json.loads(text) if text.startswith("[") else [json.loads(line) for line in text.splitlines() if line]
    state = [{key: row.get(key) for key in ("Service", "State", "Health", "ExitCode")} for row in rows]
    errors = {}
    for service in ("postgres", "redis", "rustfs", "rustfs-init", "migrator", "api", "admin", "dashboard"):
        logs = command(COMPOSE + ["logs", "--no-color", "--tail", "100", service], check=False)
        selected = [scrub(line) for line in (logs.stdout + logs.stderr).splitlines()
                    if re.search(r"(?i)error|exception|fatal|failed|unhealthy|denied|not found", line)]
        if selected:
            errors[service] = selected[-30:]
    evidence = {"services": state, "errorLines": errors}
    save("diagnostics.json", evidence)
    print(json.dumps(evidence, indent=2))


def complete() -> None:
    """Fail closed unless every independent installed-system gate completed."""
    inputs = {
        "archive": EVIDENCE / "archive.json",
        "configuration": EVIDENCE / "configuration.json",
        "startup": EVIDENCE / "startup.json",
        "api": EVIDENCE / "api.json",
        "browser": ROOT / ".artifacts/installed-browser/evidence.json",
        "recovery": EVIDENCE / "recovery.json",
    }
    result = {"commit": os.environ.get("GITHUB_SHA"), "passed": False, "gates": {}}
    for name, path in inputs.items():
        item = json.loads(path.read_text())
        passed = item.get("cleanSourceOnly") if name == "archive" else (
            item.get("completed") if name in {"configuration", "startup"} else item.get("passed"))
        result["gates"][name] = {"passed": passed is True, "checks": len(item.get("checks", []))}
        if passed is not True:
            save("summary.json", result)
            raise InstallationFailure("An installed-system acceptance gate did not pass")
    result["scope"] = "Fresh private source ZIP, Production Compose, real UI onboarding and operations, local SMTP, S3 access, isolated data restoration and repeat migration."
    result["limits"] = ["Local HTTP on a disposable Linux host; no public deployment.",
                        "Mailpit receives SMTP locally; no external delivery claim.",
                        "Current-version migration replay; no previous Fleet release upgrade claim."]
    image_output = command(COMPOSE + ["images", "--format", "json"]).stdout.strip()
    images = json.loads(image_output) if image_output.startswith("[") else [
        json.loads(line) for line in image_output.splitlines() if line]
    save("images.json", images)
    result["passed"] = True
    save("summary.json", result)
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("phase", choices=["prepare", "ready", "diagnostics", "complete"])
    args = parser.parse_args()
    try:
        {"prepare": prepare, "ready": ready, "diagnostics": diagnostics, "complete": complete}[args.phase]()
    except InstallationFailure as error:
        print(f"Installation {args.phase} failed: {error}")
        raise SystemExit(1) from None
    except (Exception, KeyboardInterrupt) as error:
        # An unexpected subprocess/HTTP exception may contain secret configuration.
        print(f"Installation {args.phase} failed ({type(error).__name__}); inspect sanitized diagnostics.")
        raise SystemExit(1) from None
