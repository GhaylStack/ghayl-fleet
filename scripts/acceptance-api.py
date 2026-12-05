#!/usr/bin/env python3
"""Migrate, seed and exercise the real API against a disposable PostgreSQL database.

Run through scripts/with-postgres.py after a Release build. No tokens or generated
credentials are printed. Logs/evidence stay under the ignored .artifacts directory.
"""

from __future__ import annotations

import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
from zoneinfo import ZoneInfo
import json
import os
from pathlib import Path
import secrets
import socket
import subprocess
import time
import urllib.error
import urllib.request


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", default="dotnet")
    args = parser.parse_args()
    if not os.environ.get("FLEET_TEST_CONNECTION"):
        parser.error("Run through scripts/with-postgres.py with a disposable database.")
    root = Path(__file__).resolve().parents[1]
    evidence_dir = root / ".artifacts" / "api-acceptance"
    evidence_dir.mkdir(parents=True, exist_ok=True)
    api_dir = root / "src/Host/GhaylFleet.Api/bin/Release/net11.0"
    migrator_dir = root / "src/Host/GhaylFleet.DbMigrator/bin/Release/net11.0"
    if not (api_dir / "GhaylFleet.Api.dll").exists() or not (migrator_dir / "GhaylFleet.DbMigrator.dll").exists():
        parser.error("Build API and DbMigrator in Release first.")
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", 0))
        port = probe.getsockname()[1]
    base = f"http://127.0.0.1:{port}"
    admin_password = secrets.token_urlsafe(24) + "aA1!"
    env = {
        **os.environ,
        "DatabaseOptions__ConnectionString": os.environ["FLEET_TEST_CONNECTION"],
        "DOTNET_ENVIRONMENT": "Development",
        "ASPNETCORE_ENVIRONMENT": "Development",
        "ASPNETCORE_URLS": base,
        "Seed__Demo": "false",
        "Seed__DefaultAdminPassword": admin_password,
        "JwtOptions__SigningKey": secrets.token_hex(48),
        "CachingOptions__Redis": "",
        "Logging__LogLevel__Default": "Warning",
        "OpenTelemetryOptions__Exporter__Otlp__Enabled": "false",
        "AWS_EC2_METADATA_DISABLED": "true",
    }
    checks: list[str] = []
    failure: str | None = None
    completed = False
    process: subprocess.Popen | None = None

    def check(condition: bool, label: str) -> None:
        if not condition:
            raise AssertionError(label)
        checks.append(label)
        print("PASS " + label, flush=True)

    def request(method: str, path: str, body=None, *, token="", tenant="root", language="en-US"):
        headers = {"tenant": tenant, "Accept": "application/json", "Accept-Language": language}
        if token:
            headers["Authorization"] = "Bearer " + token
        data = None
        if body is not None:
            data = json.dumps(body).encode()
            headers["Content-Type"] = "application/json"
        req = urllib.request.Request(base + path, data=data, headers=headers, method=method)
        try:
            response = urllib.request.urlopen(req, timeout=30)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            text = response.read().decode()
            try:
                payload = json.loads(text) if text else None
            except json.JSONDecodeError:
                payload = text
            return response.status, payload

    try:
        with (evidence_dir / "migrator.log").open("w") as log:
            subprocess.run([args.dotnet, "GhaylFleet.DbMigrator.dll", "apply", "--seed"],
                           cwd=migrator_dir, env=env, stdout=log, stderr=subprocess.STDOUT,
                           check=True, timeout=120)
        check(True, "Fresh PostgreSQL migrations and root seed")
        with (evidence_dir / "api.log").open("w") as log:
            process = subprocess.Popen([args.dotnet, "GhaylFleet.Api.dll"], cwd=api_dir, env=env,
                                       stdout=log, stderr=subprocess.STDOUT)
        ready = False
        deadline = time.monotonic() + 90
        while time.monotonic() < deadline:
            if process.poll() is not None:
                raise RuntimeError("API exited during startup; inspect local api.log.")
            try:
                status, _ = request("GET", "/health/live")
                if status == 200:
                    ready = True
                    break
            except (urllib.error.URLError, TimeoutError):
                pass
            time.sleep(0.3)
        check(ready, "API liveness after explicit migration")
        status, _ = request("GET", "/api/v1/fleet/vehicles")
        check(status == 401, "Unauthenticated Fleet access rejected")
        status, auth = request("POST", "/api/v1/identity/token/issue",
                               {"email": "admin@root.com", "password": admin_password})
        check(status == 200 and bool(auth.get("accessToken")), "Real root administrator authentication")
        token = auth["accessToken"]

        def fleet(method, path, body=None, expected=200):
            status, result = request(method, "/api/v1/fleet" + path, body, token=token)
            if status != expected:
                detail = result.get("title", "") if isinstance(result, dict) else ""
                raise AssertionError(f"{method} {path}: expected {expected}, received {status}; {detail}")
            return result

        settings = fleet("GET", "/settings")
        settings.update(mode="personal", currency="OMR", timeZone="Asia/Muscat",
                        distanceUnit="km", volumeUnit="litre", requireTripApproval=False,
                        requireDriverAssignment=False, dueSoonDays=30, workspaceName="Acceptance fleet")
        fleet("PUT", "/settings", settings)
        check(True, "Personal profile persists without mandatory approvals or driver")
        vehicle_body = {"code": "ACCEPT-001", "registration": "TEST-001", "make": "Test",
                        "model": "Acceptance", "year": 2026, "odometerKm": 1000}
        vehicle = fleet("POST", "/vehicles", vehicle_body)
        check(fleet("GET", "/vehicles/" + vehicle["id"])["code"] == "ACCEPT-001", "Vehicle persisted and retrieved")
        status, conflict = request("PUT", "/api/v1/fleet/vehicles/" + vehicle["id"],
                                   {**vehicle_body, "revision": 0}, token=token, language="ar-OM")
        check(status == 409, "Stale vehicle revision rejected")
        detail = conflict.get("detail", "") if isinstance(conflict, dict) else ""
        check(any("\u0600" <= char <= "\u06ff" for char in detail), "API conflict is localized in Arabic")
        now = datetime.now(timezone.utc)
        trip_body = {"title": "Acceptance journey", "origin": "Depot", "destination": "Workshop",
                     "startUtc": (now - timedelta(minutes=1)).isoformat(),
                     "endUtc": (now + timedelta(hours=1)).isoformat()}
        trips = [fleet("POST", "/trips", trip_body), fleet("POST", "/trips", trip_body)]

        def schedule(trip):
            return request("POST", "/api/v1/fleet/trips/" + trip["id"] + "/schedule",
                           {"vehicleId": vehicle["id"], "driverId": None, "revision": trip["revision"]}, token=token)

        with ThreadPoolExecutor(max_workers=2) as pool:
            results = list(pool.map(schedule, trips))
        check(sorted(status for status, _ in results) == [200, 409], "Concurrent overlapping bookings: exactly one accepted")
        trip = next(body for status, body in results if status == 200)
        trip = fleet("POST", "/trips/" + trip["id"] + "/start", {"odometerKm": 1000, "revision": trip["revision"]})
        trip = fleet("POST", "/trips/" + trip["id"] + "/complete", {"odometerKm": 1025, "revision": trip["revision"]})
        check(trip["status"] == "completed", "Trip schedule/start/complete lifecycle persists")
        inspection = fleet("POST", "/inspections", {"vehicleId": vehicle["id"], "odometerKm": 1025,
            "items": [{"label": "Brakes", "result": "fail", "notes": "Acceptance defect"}],
            "blocksOperation": True, "createWorkOrder": True})
        check(bool(inspection.get("workOrderId")), "Failed inspection creates a linked work order")
        blocked_trip = fleet("POST", "/trips", trip_body)
        status, _ = schedule(blocked_trip)
        check(status == 409, "Unsafe vehicle cannot be allocated")
        parts = fleet("POST", "/parts", {"sku": "ACCEPT-PART", "name": "Test filter", "reorderPoint": 2, "unitCost": 5})
        part_id = parts["id"]
        fleet("POST", f"/parts/{part_id}/movements", {"type": "receipt", "quantity": 3, "reason": "Acceptance receipt"})

        def issue(_):
            return request("POST", f"/api/v1/fleet/parts/{part_id}/movements",
                           {"type": "issue", "quantity": 2, "reason": "Acceptance issue"}, token=token)

        with ThreadPoolExecutor(max_workers=2) as pool:
            stock_results = list(pool.map(issue, [0, 1]))
        check(sorted(status for status, _ in stock_results) == [200, 409], "Concurrent stock issues cannot overdraw")
        rows = [{**vehicle_body, "code": "IMPORT-001", "registration": "IMPORT-001"}, vehicle_body]
        preview = fleet("POST", "/vehicles/import", {"vehicles": rows, "validateOnly": True})
        check(not preview["valid"] and not preview["imported"], "Invalid import preview reports errors without persistence")
        check(fleet("GET", "/vehicles?search=IMPORT-001")["totalCount"] == 0, "Import preview leaves no partial records")
        status, exported = request("GET", "/api/v1/fleet/exports/vehicles.csv", token=token)
        check(status == 200 and "ACCEPT-001" in exported, "Scoped CSV export contains persisted vehicle")
        summary = fleet("GET", "/summary")
        check(summary["totalVehicles"] == 1 and summary["openWorkOrders"] >= 1, "Action center summarizes actual records")
        report_day = datetime.now(timezone.utc).astimezone(ZoneInfo("Asia/Muscat")).date()
        report = fleet("GET", "/reports?from=" + (report_day - timedelta(days=1)).isoformat() + "&to=" + report_day.isoformat())
        check(report["completedTrips"] == 1 and report["distanceKm"] == 25, "Report reflects completed journey and recorded distance")
        status, _ = request("POST", "/api/v1/tenants", {
            "id": "fleet-acceptance-other", "name": "Acceptance other workspace",
            "connectionString": None, "adminEmail": "other-admin@example.test",
            "adminPassword": admin_password, "issuer": None,
        }, token=token)
        check(status == 201, "Second tenant provisioned through the real administrative API")
        provisioned = False
        deadline = time.monotonic() + 90
        while time.monotonic() < deadline:
            status, provision = request("GET", "/api/v1/tenants/fleet-acceptance-other/provisioning", token=token)
            if status == 200 and str(provision.get("status", "")).lower() == "completed":
                provisioned = True
                break
            if status == 200 and str(provision.get("status", "")).lower() == "failed":
                raise AssertionError("Second tenant provisioning failed; inspect local API log.")
            time.sleep(0.5)
        check(provisioned, "Second tenant migration and seed completed")
        status, other_auth = request("POST", "/api/v1/identity/token/issue",
            {"email": "other-admin@example.test", "password": admin_password}, tenant="fleet-acceptance-other")
        check(status == 200 and bool(other_auth.get("accessToken")), "Independent tenant administrator authentication")
        other_token = other_auth["accessToken"]
        status, other_rows = request("GET", "/api/v1/fleet/vehicles", token=other_token, tenant="fleet-acceptance-other")
        check(status == 200 and other_rows["totalCount"] == 0, "New tenant cannot list another tenant's vehicles")
        status, _ = request("GET", "/api/v1/fleet/vehicles/" + vehicle["id"], token=other_token, tenant="fleet-acceptance-other")
        check(status == 404, "Cross-tenant vehicle identifier is inaccessible")
        # GhaylStack deliberately resolves authenticated callers by the verified
        # tenant claim before considering the anonymous/login tenant header.
        status, header_rows = request("GET", "/api/v1/fleet/vehicles", token=other_token, tenant="root")
        check(status == 200 and header_rows["totalCount"] == 0,
              "JWT tenant claim takes precedence over a conflicting request header")
        status, _ = request("GET", "/api/v1/fleet/vehicles/" + vehicle["id"], token=other_token, tenant="root")
        check(status == 404, "Conflicting tenant header cannot disclose a cross-tenant record")
        status, other_vehicle = request("POST", "/api/v1/fleet/vehicles",
            {**vehicle_body, "code": "ACCEPT-OTHER", "registration": "TEST-OTHER"}, token=other_token, tenant="root")
        check(status == 200 and fleet("GET", "/vehicles")["totalCount"] == 1,
              "Conflicting tenant header cannot write into the other workspace")
        status, _ = request("GET", "/api/v1/fleet/vehicles/" + other_vehicle["id"],
                            token=other_token, tenant="fleet-acceptance-other")
        check(status == 200, "Header-conflict write remains in the authenticated tenant")
        completed = True
    except Exception as error:
        if isinstance(error, (AssertionError, RuntimeError, subprocess.SubprocessError, urllib.error.URLError)):
            failure = str(error)
        else:
            # Unexpected payloads may contain sensitive information. Record the
            # failure type without printing their content or generated credentials.
            failure = type(error).__name__ + " during acceptance; inspect local logs."
        print("FAIL " + failure, flush=True)
    finally:
        if process is not None and process.poll() is None:
            process.terminate()
            try:
                process.wait(timeout=15)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()
        if not completed and failure is None:
            failure = "Acceptance interrupted before completion."
        record = {"completedAtUtc": datetime.now(timezone.utc).isoformat(),
                  "passed": completed and failure is None, "checks": checks, "failure": failure,
                  "scope": "Real HTTP API, explicit migrations and disposable PostgreSQL; synthetic records."}
        (evidence_dir / "evidence.json").write_text(json.dumps(record, indent=2), encoding="utf-8")
    return 0 if failure is None else 1


if __name__ == "__main__":
    raise SystemExit(main())
