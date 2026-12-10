"""Build and exercise a synthetic Ghayl Fleet app on a local iOS Simulator."""

import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import platform
import plistlib
import re
import shlex
import shutil
import subprocess
import tarfile
import time
import uuid


SCHEME = "GhaylFleetSimulatorProbe"
ROUTE = "ghaylfleetmobile://ios-sqlcipher-smoke"
FIXTURE_MARKER = b"Ghayl synthetic simulator smoke"


def invoke(*command, cwd=None, env=None, log=None, timeout=60, check=True):
    if log is not None:
        with log.open("wb") as output:
            completed = subprocess.run(
                command, cwd=cwd, env=env, stdout=output,
                stderr=subprocess.STDOUT, timeout=timeout, check=False,
            )
    else:
        completed = subprocess.run(
            command, cwd=cwd, env=env, capture_output=True, timeout=timeout, check=False,
        )
    if check and completed.returncode:
        detail = f"See {log.name}." if log is not None else completed.stderr.decode(errors="replace").strip()
        raise RuntimeError(f"{command[0]} returned {completed.returncode}. {detail}")
    return completed


def only(paths, description):
    paths = list(paths)
    if len(paths) != 1:
        raise RuntimeError(f"Expected exactly one {description}, found {len(paths)}")
    return paths[0]


def wait_for_report(folder, name, timeout=45):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        try:
            value = json.loads((folder / f"{name}.json").read_bytes())
        except (FileNotFoundError, json.JSONDecodeError):
            time.sleep(0.25)
            continue
        if value.get("status") != "pass":
            raise RuntimeError(f"{name} failed at {value.get('step', 'unknown')}")
        return value
    raise RuntimeError(f"Timed out waiting for the installed app to report {name}")


def verify_ciphertext(path):
    data = path.read_bytes()
    if len(data) < 512 or data.startswith(b"SQLite format 3\0") or FIXTURE_MARKER in data:
        raise RuntimeError("Expected an encrypted database without the synthetic plaintext marker")
    return hashlib.sha256(data).hexdigest()


def checkout(revision, source):
    repo = Path(__file__).resolve().parents[3]
    sha = invoke("git", "rev-parse", "--verify", "--end-of-options", revision + "^{commit}", cwd=repo).stdout.decode().strip()
    archive = invoke("git", "archive", "--format=tar", f"{sha}:clients/mobile", cwd=repo).stdout
    source.mkdir()
    with tarfile.open(fileobj=io.BytesIO(archive)) as files:
        files.extractall(source, filter="data")
    fixture = source / "tests/ios-sqlcipher-route.tsx"
    route = source / "app/ios-sqlcipher-smoke.tsx"
    if route.exists():
        raise RuntimeError("The smoke route already exists in the checked-in product app")
    shutil.copyfile(fixture, route)
    return sha


def run_probe(args):
    if platform.system() != "Darwin":
        raise RuntimeError("iOS Simulator requires a Mac with Xcode and an installed iOS runtime")
    for tool in ("git", "node", "npm", "pod", "xcodebuild", "xcrun"):
        if not shutil.which(tool):
            raise RuntimeError(f"Missing required local tool {tool}")

    def sim(*command, **options):
        return invoke("xcrun", "simctl", *command, **options)

    devices = json.loads(sim("list", "devices", "available", "-j").stdout)["devices"]
    runtime, device = only(
        ((r, d) for r, entries in devices.items() if ".iOS-" in r
         for d in entries if d["udid"].upper() == args.udid),
        "available iOS Simulator with the requested UDID",
    )
    work = args.work_dir.resolve()
    work.mkdir(parents=True, exist_ok=False)
    source = work / "mobile"
    sha = checkout(args.revision, source)
    bundle = "com.example.ghaylfleet.smoke.t" + uuid.uuid4().hex
    env = {key: value for key, value in os.environ.items()
           if not key.startswith(("MOBILE_", "EXPO_PUBLIC_", "EXPO_TOKEN"))}
    env.update({"CI": "1", "EXPO_NO_TELEMETRY": "1", "EXPO_OFFLINE": "1",
                "COCOAPODS_DISABLE_STATS": "true", "MOBILE_BUNDLE_ID": bundle, "MOBILE_APP_NAME": SCHEME})
    metadata = {"commit": sha, "bundle": bundle, "simulator": device["name"],
                "runtime": runtime, "xcode": invoke("xcodebuild", "-version").stdout.decode().strip()}
    (work / "build-inputs.json").write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8")
    print(f"Building synthetic Simulator fixture from {sha}", flush=True)
    invoke("npm", "ci", "--no-audit", "--no-fund", cwd=source, env=env,
           log=work / "npm.log", timeout=1800)
    invoke("node", "node_modules/expo/bin/cli", "prebuild", "--platform", "ios", "--no-install",
           cwd=source, env=env, log=work / "expo-prebuild.log", timeout=600)
    ios = source / "ios"
    properties = json.loads((ios / "Podfile.properties.json").read_bytes())
    if properties.get("expo.sqlite.useSQLCipher") != "true":
        raise RuntimeError("Expo prebuild did not enable the iOS SQLCipher pod configuration")
    (ios / ".xcode.env.local").write_text(
        f"export NODE_BINARY={shlex.quote(shutil.which('node'))}\n", encoding="utf-8"
    )
    invoke("pod", "install", cwd=ios, env=env, log=work / "pods.log", timeout=1800)
    workspace = only(ios.glob("*.xcworkspace"), "CocoaPods Xcode workspace")
    derived = work / "derived"
    invoke("xcodebuild", "-workspace", str(workspace), "-scheme", workspace.stem,
           "-configuration", "Release", "-destination", f"platform=iOS Simulator,id={args.udid}",
           "-derivedDataPath", str(derived), "CODE_SIGNING_ALLOWED=NO", "build",
           cwd=ios, env=env, log=work / "xcodebuild.log", timeout=2700)
    app = only((derived / "Build/Products/Release-iphonesimulator").glob("*.app"), "Simulator application")
    with (app / "Info.plist").open("rb") as info:
        if plistlib.load(info)["CFBundleIdentifier"] != bundle:
            raise RuntimeError("Built application identifier differs from the disposable fixture")
    if not (app / "main.jsbundle").is_file():
        raise RuntimeError("Expected a bundled Release app without a Metro server")

    if device["state"] != "Booted":
        sim("boot", args.udid)
    sim("bootstatus", args.udid, "-b", timeout=300)
    sim("install", args.udid, str(app), timeout=120)
    sim("launch", args.udid, bundle)
    container = Path(sim("get_app_container", args.udid, bundle, "data").stdout.decode().strip())
    folder = container / "Documents/ghayl-simulator-smoke"
    sim("openurl", args.udid, ROUTE + "?phase=write")
    written = wait_for_report(folder, "write")
    verify_ciphertext(folder / "queue.db")
    sim("terminate", args.udid, bundle)
    # Opening the URL from a terminated process exercises the cold-launch route.
    sim("openurl", args.udid, ROUTE + "?phase=reopen")
    reopened = wait_for_report(folder, "reopen")
    payload_hash = written.get("payloadSha256", "")
    if not re.fullmatch(r"[a-f0-9]{64}", payload_hash) or payload_hash != reopened.get("payloadSha256"):
        raise RuntimeError("The frozen inspection payload changed after a cold launch")
    wait_for_report(folder, "lifecycle-ready")
    sim("io", args.udid, "screenshot", str(work / "foreground.png"))
    sim("launch", args.udid, "com.apple.Preferences")
    time.sleep(1.5)
    sim("launch", args.udid, bundle)
    lifecycle = wait_for_report(folder, "lifecycle")
    if lifecycle.get("observed") != ["background", "active"]:
        raise RuntimeError("The app did not observe background and return-to-foreground events")
    sim("io", args.udid, "screenshot", str(work / "foreground-after-return.png"))
    metadata.update({"write": written, "coldReopen": reopened, "lifecycle": lifecycle,
                     "dbSha256": verify_ciphertext(folder / "queue.db")})
    (work / "result.json").write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8")
    print(f"PASS iOS Simulator SQLCipher write, cold reopen, wrong/missing key rejection and lifecycle. {work}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--udid", required=True, type=str.upper, help="UDID of a disposable iOS Simulator")
    parser.add_argument("--work-dir", required=True, type=Path, help="New directory for source, build and evidence")
    parser.add_argument("--revision", default="HEAD", help="Committed revision containing this fixture")
    args = parser.parse_args()
    if not re.fullmatch(r"[0-9A-F]{8}(?:-[0-9A-F]{4}){3}-[0-9A-F]{12}", args.udid):
        parser.error("--udid must be a Simulator UUID")
    try:
        run_probe(args)
    except (OSError, RuntimeError, subprocess.SubprocessError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
