#!/usr/bin/env python3
"""Local Ghayl Fleet launcher. Python 3.11+, standard library only."""

import argparse
import http.client
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import time
from urllib.parse import urlsplit
import webbrowser

ROOT = Path(__file__).resolve().parent
DEPLOY = ROOT / "deploy" / "docker"
WINDOWS = os.name == "nt"
DEMO = "https://ghaylstack.github.io/fleet-demo/?lang="
COMPOSE = ["docker", "compose", "--env-file", ".env", "-f", "docker-compose.yml"]
GUIDE = "docs/FIRST-RUN.md"


class Problem(Exception):
    """Only messages safe to show to operators."""


def tool_env():
    env = os.environ.copy()
    if WINDOWS and not shutil.which("docker.exe"):
        for var, folder in (("PROGRAMFILES", "Docker/Docker"),
                            ("LOCALAPPDATA", "Programs/DockerDesktop"),
                            ("LOCALAPPDATA", "Programs/Docker/Docker")):
            if var not in env:
                continue
            directory = Path(env[var]) / folder / "resources/bin"
            if (directory / "docker.exe").is_file():
                env["PATH"] = str(directory) + os.pathsep + env.get("PATH", "")
                break
    # A parent PowerShell 7 session may put incompatible modules before the
    # Windows PowerShell 5.1 built-ins used by setup.ps1 for private file ACLs.
    if WINDOWS:
        modules = Path(os.environ["SYSTEMROOT"]) / "System32/WindowsPowerShell/v1.0/Modules"
        env["PSMODULEPATH"] = str(modules) + os.pathsep + env.get("PSMODULEPATH", "")
    # cmd.exe can lose the entire search path when it exceeds its length limit.
    if WINDOWS and len(env.get("PATH", "")) >= 7500:
        tools = ("powershell.exe", "docker.exe", "cmd.exe", "wsl.exe")
        dirs = [str(Path(path).parent) for name in tools
                if (path := shutil.which(name, path=env["PATH"]))]
        dirs.extend([os.environ["SYSTEMROOT"], str(Path(os.environ["SYSTEMROOT"]) / "System32")])
        env["PATH"] = os.pathsep.join(dict.fromkeys(dirs))
    return env


def probe(args, env, hint, cwd=ROOT):
    # Never echo Docker contexts, rendered configuration, stderr or credentials.
    try:
        result = subprocess.run(args, cwd=cwd, env=env, capture_output=True,
                                timeout=15, check=True)
        return result.stdout.decode("utf-8").strip()
    except (OSError, subprocess.SubprocessError, UnicodeError):
        raise Problem(hint) from None


def local_endpoint(endpoint):
    if WINDOWS:
        return endpoint.lower() in ("npipe:////./pipe/docker_engine",
                                    "npipe:////./pipe/dockerdesktoplinuxengine")
    return endpoint.startswith("unix:///")


def doctor(env, tr):
    files = [DEPLOY / ".env.example", DEPLOY / "docker-compose.yml"]
    if WINDOWS:
        files.extend([ROOT / "run-local.cmd", ROOT / "run-local.ps1", DEPLOY / "setup.ps1"])
    else:
        files.append(DEPLOY / "setup.sh")
    if not all(file.is_file() for file in files):
        raise Problem(tr("فك ضغط المشروع كاملًا ثم أعد المحاولة.", "Extract the complete project first."))
    if WINDOWS and not shutil.which("powershell.exe", path=env.get("PATH")):
        raise Problem(tr("تحقّق من Windows PowerShell 5.1.", "Check Windows PowerShell 5.1."))
    if not WINDOWS and not shutil.which("sh", path=env.get("PATH")):
        raise Problem(tr("ثبّت الصدفة sh.", "Install a POSIX shell (sh)."))
    print(tr("✓ ملفات التشغيل متوفرة.", "OK: launcher files found."))
    if not shutil.which("docker", path=env.get("PATH")):
        raise Problem(tr("ثبّت Docker مع Compose وأضفه إلى PATH.",
                         "Install Docker with Compose and check PATH."))
    hint = tr("اختر محرك Docker المحلي وتحقّق من DOCKER_HOST وDOCKER_CONTEXT.",
              "Select a local Docker engine. Check DOCKER_HOST and DOCKER_CONTEXT.")
    if env.get("DOCKER_HOST") and not local_endpoint(env["DOCKER_HOST"]):
        raise Problem(hint)
    endpoint = probe(["docker", "context", "inspect", "--format",
                      "{{.Endpoints.docker.Host}}"], env, hint)
    if not local_endpoint(endpoint):
        raise Problem(hint)
    version_hint = tr("ثبّت إضافة Docker Compose v2 أو أحدث.",
                      "Install the Docker Compose v2 plugin or newer.")
    version = probe(["docker", "compose", "version", "--short"], env, version_hint)
    match = re.match(r"v?(\d+)\.", version)
    if not match or int(match[1]) < 2:
        raise Problem(version_hint)
    engine = probe(["docker", "info", "--format", "{{.OSType}}"], env,
                   tr("شغّل Docker ثم تحقّق من docker info.",
                      "Start Docker and verify docker info."))
    if engine != "linux":
        raise Problem(tr("فعّل حاويات Linux في Docker.", "Switch Docker to Linux containers."))
    print(tr("✓ محرك Docker المحلي وحاويات Linux وCompose جاهزة.",
             "OK: local Docker engine, Linux containers and Compose."))
    if (DEPLOY / ".env").exists():
        print(tr("يوجد إعداد سابق. احتفظ به مع بياناتك.", "Existing configuration found. Keep it with your data."))
    else:
        print(tr("سينشئ التشغيل الأول ملف إعداد خاصًا. يحتاج البناء إلى الإنترنت.",
                 "First run creates a private configuration. The initial build needs internet access."))


def endpoints(model):
    """Check effective Compose bindings, including inherited environment overrides."""
    services = model["services"]
    for service in services.values():
        if service.get("network_mode") == "host" or any(
                port.get("host_ip") != "127.0.0.1" for port in service.get("ports", [])):
            raise ValueError
    api = services["api"]["environment"]
    admin = services["admin"]["environment"]
    urls = {
        "api": admin["GHAYL_API_URL"],
        "admin": api["CorsOptions__AllowedOrigins__0"],
        "dashboard": api["CorsOptions__AllowedOrigins__1"],
        "rustfs": api["Storage__S3__PresignServiceUrl"],
    }
    if (services["dashboard"]["environment"]["GHAYL_API_URL"] != urls["api"]
            or admin["GHAYL_DASHBOARD_URL"] != urls["dashboard"]):
        raise ValueError
    for name, target in (("api", 8080), ("admin", 80), ("dashboard", 80), ("rustfs", 9000)):
        origin = urls[name]
        if not re.fullmatch(r"http://(?:localhost|127\.0\.0\.1)(?::[1-9][0-9]{0,4})?", origin):
            raise ValueError
        ports = [int(p["published"]) for p in services[name]["ports"]
                 if p["target"] == target and p.get("protocol", "tcp") == "tcp"]
        if ports != [urlsplit(origin).port or 80]:
            raise ValueError
    return urls


def configuration(env, tr):
    hint = tr("تحقّق من عناوين localhost والمنافذ في deploy/docker/.env وإعدادات الطرفية.",
              "Check loopback URLs and ports in deploy/docker/.env and your shell overrides.")
    raw = probe(COMPOSE + ["config", "--format", "json"], env, hint, DEPLOY)
    try:
        model = json.loads(raw)
        return model["name"], endpoints(model)
    except (KeyError, ValueError, TypeError, AttributeError):
        raise Problem(hint) from None


def launch(command, cwd, env, tr):
    try:
        subprocess.run(command, cwd=cwd, env=env, check=True)
    except (OSError, subprocess.SubprocessError):
        raise Problem(tr("تعذّر إكمال التشغيل. راجع دليل التشغيل الأول.",
                         "Startup did not complete. See the first-run guide.")) from None


def ready(origin):
    # Connect directly to loopback, without environment proxies or redirects.
    connection = http.client.HTTPConnection("127.0.0.1", urlsplit(origin).port or 80, timeout=2)
    try:
        connection.request("GET", "/health/ready")
        return connection.getresponse().status == 200
    except (OSError, http.client.HTTPException):
        return False
    finally:
        connection.close()


def run(env, tr):
    doctor(env, tr)
    if (DEPLOY / ".env").is_symlink():
        raise Problem(tr("استخدم ملف إعداد محليًا عاديًا.", "Use a regular local configuration file."))
    if (DEPLOY / ".env").exists():
        # Compose up runs migrations. Do not apply a new build over an existing database.
        project, _ = configuration(env, tr)
        hint = tr("راجع دليل الترقية قبل تشغيل تثبيت موجود.",
                  "Follow the upgrade guide before starting an existing installation.")
        label = "label=com.docker.compose.project=" + project
        for cmd in (["docker", "volume", "ls"], ["docker", "ps", "-a"]):
            if probe(cmd + ["--filter", label, "--quiet"], env, hint):
                raise Problem(hint)
    print(tr("جاري إعداد غيل فليت وبناء الخدمات…", "Preparing Fleet and building services…"), flush=True)
    if WINDOWS:
        launch(["cmd.exe", "/d", "/c", "run-local.cmd"], ROOT, env, tr)
        _, urls = configuration(env, tr)
    else:
        launch(["sh", "setup.sh", "--non-interactive"], DEPLOY, env, tr)
        _, urls = configuration(env, tr)
        launch(COMPOSE + ["up", "-d", "--build"], DEPLOY, env, tr)
        launch(COMPOSE + ["ps", "-a"], DEPLOY, env, tr)
    print(tr("بانتظار جاهزية الخادم…", "Waiting for the API…"), flush=True)
    deadline = time.monotonic() + 60
    while not ready(urls["api"]):
        if time.monotonic() >= deadline:
            raise Problem(tr("لم يؤكد الخادم جاهزيته. افحص migrator وrustfs-init في deploy/docker.",
                             "API readiness unconfirmed. Check migrator and rustfs-init in deploy/docker.")
                          + " docker compose ps -a")
        time.sleep(2)
    print(tr("الخادم جاهز. افتح الإدارة", "API ready. Open Admin"), urls["admin"])
    print(tr("استخدم root وadmin@root.com وكلمة SEED_ADMIN_PASSWORD الخاصة في deploy/docker/.env ثم غيّرها.",
             "Use root and admin@root.com with SEED_ADMIN_PASSWORD from private deploy/docker/.env. Change it."))
    print(tr("أنشئ مساحة عمل وحساب مدير، ثم افتح", "Create a workspace and administrator, then open"),
          urls["dashboard"])


def main(argv=None):
    parser = argparse.ArgumentParser(add_help=False, allow_abbrev=False, prog="python g.py")
    parser.add_argument("command", nargs="?", choices=["doctor", "run", "demo"])
    parser.add_argument("--lang", choices=["ar", "en"], default="ar")
    parser.add_argument("-h", "--help", action="store_true")
    args = parser.parse_args(argv)
    def tr(ar, en):
        return ar if args.lang == "ar" else en
    if args.help or not args.command:
        print("Ghayl Fleet | غيل فليت\npython g.py [doctor|run|demo] [--lang ar|en]")
        print("doctor  ", tr("افحص متطلبات التشغيل دون تعديل.", "Check local prerequisites without changes."))
        print("run     ", tr("ابدأ تثبيتًا محليًا جديدًا باستخدام Docker.", "Start a fresh local Docker installation."))
        print("demo    ", tr("افتح تجربة المتصفح دون Docker.", "Open the browser demo without Docker."))
        print("docs/CLI.md")
        return 0
    if args.command == "demo":
        url = DEMO + args.lang
        print(url, flush=True)
        try:
            if webbrowser.open(url):
                return 0
        except (webbrowser.Error, OSError):
            pass
        print(tr("افتح الرابط أعلاه يدويًا.", "Open the link above manually."))
        return 1
    try:
        if args.command == "doctor":
            doctor(tool_env(), tr)
        else:
            run(tool_env(), tr)
        return 0
    except Problem as error:
        print(error, GUIDE, file=sys.stderr)
        return 1
    except KeyboardInterrupt:
        return 130


if __name__ == "__main__":
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(encoding="utf-8")
    sys.exit(main())
