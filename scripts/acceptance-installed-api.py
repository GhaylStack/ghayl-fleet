#!/usr/bin/env python3
"""Exercise an already running, disposable Production Compose installation.

Only the synthetic ``installed-api`` tenant is modified. The install phase needs
an empty acceptance installation; later phases reuse its private state file.
Credentials and password-reset tokens are written with mode 0600 to --state-file,
never to stdout or --evidence. Upload ONLY the explicitly selected evidence JSON.

Root password: FLEET_ACCEPTANCE_ROOT_PASSWORD_FILE, or SEED_ADMIN_PASSWORD.
Mail is delivered by the application through SMTP to the local Mailpit catcher.
The recovery phase consumes a reset token issued before backup, proving that the
restored Valkey Data Protection key ring can decrypt existing identity tokens.
"""

from __future__ import annotations

import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
import hashlib
import html
import ipaddress
import json
import os
from pathlib import Path
import re
import secrets
import stat
import time
import urllib.error
import urllib.parse
import urllib.request
from zoneinfo import ZoneInfo


TENANT = "installed-api"
ADMIN_EMAIL = "installed-api-admin@example.test"
FLEET = "/api/v1/fleet"
IDENTITY = "/api/v1/identity"
FILES = "/api/v1/files"


class AcceptanceFailure(RuntimeError):
    """Only constant, nonsecret diagnostic text may be attached to this error."""


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        # Never forward authorization or signed URLs through an unexpected redirect.
        return None


HTTP = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())


def local_origin(value: str, name: str) -> str:
    parsed = urllib.parse.urlsplit(value)
    if (parsed.scheme not in {"http", "https"} or parsed.username or parsed.password
            or parsed.query or parsed.fragment or parsed.path not in {"", "/"}):
        raise AcceptanceFailure(name + " must be an absolute loopback HTTP(S) origin")
    host = parsed.hostname or ""
    try:
        loopback = ipaddress.ip_address(host).is_loopback
    except ValueError:
        loopback = host == "localhost"
    if not loopback:
        raise AcceptanceFailure(name + " must target the disposable local installation")
    return urllib.parse.urlunsplit((parsed.scheme, parsed.netloc, "", "", ""))


def write_private(path: Path, value: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
    if path.is_symlink():
        raise AcceptanceFailure("Private state path cannot be a symbolic link")
    temporary = path.with_name(path.name + "." + secrets.token_hex(6) + ".tmp")
    descriptor = os.open(temporary, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o600)
    with os.fdopen(descriptor, "w", encoding="utf-8") as stream:
        json.dump(value, stream, indent=2)
        stream.write("\n")
    os.replace(temporary, path)
    os.chmod(path, 0o600)


def read_private(path: Path) -> dict:
    if path.is_symlink() or not path.is_file():
        raise AcceptanceFailure("Private acceptance state file is missing or invalid")
    if os.name != "nt" and stat.S_IMODE(path.stat().st_mode) & 0o077:
        raise AcceptanceFailure("Private acceptance state file must have mode 0600")
    state = json.loads(path.read_text(encoding="utf-8"))
    if state.get("schemaVersion") != 1 or state.get("tenant") != TENANT or not state.get("installed"):
        raise AcceptanceFailure("State does not describe a completed installed-api acceptance run")
    return state


def request(method: str, url: str, *, body=None, data: bytes | None = None,
            headers: dict | None = None) -> tuple[int, object]:
    request_headers = {"Accept": "application/json", **(headers or {})}
    if body is not None:
        data = json.dumps(body).encode("utf-8")
        request_headers["Content-Type"] = "application/json"
    req = urllib.request.Request(url, data=data, headers=request_headers, method=method)
    try:
        response = HTTP.open(req, timeout=30)
    except urllib.error.HTTPError as error:
        response = error
    except (urllib.error.URLError, TimeoutError, OSError) as error:
        raise AcceptanceFailure("HTTP transport unavailable (" + type(error).__name__ + ")") from None
    with response:
        content = response.read(8 * 1024 * 1024)
        content_type = response.headers.get("Content-Type", "")
        if "json" in content_type and content:
            try:
                return response.status, json.loads(content)
            except (UnicodeError, json.JSONDecodeError):
                raise AcceptanceFailure("HTTP response contains invalid JSON") from None
        return response.status, content


class Acceptance:
    def __init__(self, args: argparse.Namespace):
        self.args = args
        self.base = local_origin(args.base_url, "API URL")
        self.mailpit = local_origin(args.mailpit_url, "Mailpit URL")
        self.frontend = local_origin(args.frontend_origin, "Frontend URL")
        self.state_path = Path(args.state_file).absolute()
        self.evidence_path = Path(args.evidence).absolute()
        if self.state_path.resolve() == self.evidence_path.resolve():
            raise AcceptanceFailure("Private state and public evidence must use different paths")
        self.checks: list[str] = []
        self.state: dict = {}
        self.root_token = ""
        self.token = ""

    def check(self, condition: bool, label: str) -> None:
        if not condition:
            raise AcceptanceFailure(label)
        self.checks.append(label)
        print("PASS " + label, flush=True)

    def api(self, method: str, path: str, body=None, *, token: str | None = None,
            tenant: str = TENANT, expected: int = 200, origin: bool = False):
        headers = {"tenant": tenant, "Accept-Language": "en-US"}
        bearer = self.token if token is None else token
        if bearer:
            headers["Authorization"] = "Bearer " + bearer
        if origin:
            headers["Origin"] = self.frontend
        status, payload = request(method, self.base + path, body=body, headers=headers)
        if status != expected:
            # Never include response bodies: errors can carry user data or reset links.
            raise AcceptanceFailure(f"{method} {path.split('?')[0]} returned HTTP {status}; expected {expected}")
        return payload

    def login(self, email: str, password: str, tenant: str) -> str:
        auth = self.api("POST", IDENTITY + "/token/issue", {"email": email, "password": password},
                        token="", tenant=tenant)
        if not isinstance(auth, dict) or not auth.get("accessToken"):
            raise AcceptanceFailure("Authentication returned no access token")
        return auth["accessToken"]

    def startup(self) -> None:
        deadline = time.monotonic() + self.args.timeout
        while True:
            try:
                live = self.api("GET", "/health/live", token="", tenant="root")
                ready = self.api("GET", "/health/ready", token="", tenant="root")
                if live.get("status") == "Healthy" and ready.get("status") == "Healthy":
                    break
            except AcceptanceFailure:
                pass
            if time.monotonic() >= deadline:
                raise AcceptanceFailure("Installed API did not become live and ready before the deadline")
            time.sleep(1)
        self.check(True, "Installed API liveness and dependency readiness")
        checks = {item["name"] for item in ready.get("results", []) if item.get("status") == "Healthy"}
        self.check("redis" in checks, "Readiness includes the configured Valkey dependency")
        metadata = self.api("GET", "/", token="", tenant="root")
        self.check(metadata.get("product") == "Ghayl Fleet", "Installed API reports the Ghayl Fleet product")
        self.api("GET", FLEET + "/vehicles", token="", tenant="root", expected=401)
        self.check(True, "Anonymous Fleet access is rejected")
        password_file = os.environ.get("FLEET_ACCEPTANCE_ROOT_PASSWORD_FILE")
        password = (Path(password_file).read_text(encoding="utf-8").strip() if password_file
                    else os.environ.get("SEED_ADMIN_PASSWORD", ""))
        if not password:
            raise AcceptanceFailure("Root password environment variable or password file is required")
        self.root_token = self.login("admin@root.com", password, "root")
        self.check(True, "Root administrator authenticates through the installed API")

    def remember(self, name: str, value: object) -> None:
        self.state[name] = value
        write_private(self.state_path, self.state)

    def install(self) -> None:
        if self.state_path.exists():
            raise AcceptanceFailure("Install state already exists; use --phase verify or a fresh disposable installation")
        tenants = self.api("GET", "/api/v1/tenants?pageNumber=1&pageSize=100", token=self.root_token, tenant="root")
        tenant_ids = {item["id"] for item in tenants["items"]}
        self.check(tenants["totalCount"] == 1 and tenant_ids == {"root"},
                   "Initial installation contains only root and no existing user or demo workspaces")
        for collection in ("vehicles", "drivers", "trips", "work-orders", "inspections", "fuel-entries", "parts"):
            rows = self.api("GET", FLEET + "/" + collection, token=self.root_token, tenant="root")
            self.check(rows["totalCount"] == 0, "Root Fleet starts empty: " + collection)
        catalog = self.api("GET", "/api/v1/catalog/products?pageNumber=1&pageSize=20", token=self.root_token, tenant="root")
        self.check(catalog["totalCount"] == 0, "Root catalog has no demo products")
        self.state = {"schemaVersion": 1, "tenant": TENANT, "email": ADMIN_EMAIL,
                      "password": secrets.token_urlsafe(30) + "aA1!", "installed": False,
                      "createdAtUtc": datetime.now(timezone.utc).isoformat()}
        write_private(self.state_path, self.state)
        self.api("POST", "/api/v1/tenants", {
            "id": TENANT, "name": "Installed API acceptance", "connectionString": None,
            "adminEmail": ADMIN_EMAIL, "adminPassword": self.state["password"], "issuer": None,
        }, token=self.root_token, tenant="root", expected=201)
        deadline = time.monotonic() + self.args.timeout
        while True:
            result = self.api("GET", "/api/v1/tenants/" + TENANT + "/provisioning", token=self.root_token, tenant="root")
            status = str(result.get("status", "")).lower()
            if status == "completed":
                break
            if status == "failed" or time.monotonic() >= deadline:
                raise AcceptanceFailure("Tenant provisioning did not complete successfully")
            time.sleep(1)
        self.token = self.login(ADMIN_EMAIL, self.state["password"], TENANT)
        self.check(True, "Tenant migration, administrator seeding and independent login complete")
        rows = self.api("GET", FLEET + "/vehicles")
        self.check(rows["totalCount"] == 0, "Provisioned tenant starts without demo vehicles")
        self.create_operations()
        self.create_competitive_operations()
        self.create_files()
        self.capture_reset_email()
        self.verify_records()
        self.remember("installed", True)

    def create_operations(self) -> None:
        settings = self.api("GET", FLEET + "/settings")
        settings.update(mode="personal", currency="OMR", timeZone="Asia/Muscat", distanceUnit="km",
                        volumeUnit="litre", requireTripApproval=False, requireDriverAssignment=False,
                        dueSoonDays=30, workspaceName="Installed acceptance fleet")
        self.api("PUT", FLEET + "/settings", settings)
        self.check(True, "Personal workspace settings persist through the installed application")
        today = datetime.now(timezone.utc).date()
        vehicle = self.api("POST", FLEET + "/vehicles", {
            "code": "INST-API-001", "registration": "INSTALL-API-001", "make": "Acceptance",
            "model": "Installed vehicle", "year": today.year, "odometerKm": 1000,
            "registrationExpiry": (today + timedelta(days=365)).isoformat(),
            "insuranceExpiry": (today + timedelta(days=365)).isoformat(),
        })
        self.remember("vehicleId", vehicle["id"])
        driver = self.api("POST", FLEET + "/drivers", {
            "name": "Installed acceptance driver", "licenseNumber": "INST-LICENCE-001",
            "licenseCategories": "B", "licenseExpiry": (today + timedelta(days=365)).isoformat(),
        })
        self.remember("driverId", driver["id"])
        now = datetime.now(timezone.utc)
        trip = self.api("POST", FLEET + "/trips", {
            "title": "Installed acceptance journey", "origin": "Depot", "destination": "Workshop",
            "startUtc": (now - timedelta(minutes=1)).isoformat(),
            "endUtc": (now + timedelta(hours=2)).isoformat(),
        })
        self.remember("tripId", trip["id"])
        trip_path = FLEET + "/trips/" + trip["id"]
        trip = self.api("POST", trip_path + "/schedule", {
            "vehicleId": vehicle["id"], "driverId": driver["id"], "revision": trip["revision"],
        })
        trip = self.api("POST", trip_path + "/start", {"odometerKm": 1000, "revision": trip["revision"]})
        trip = self.api("POST", trip_path + "/complete", {"odometerKm": 1025, "revision": trip["revision"]})
        self.check(trip["status"] == "completed", "Vehicle and driver complete a scheduled journey")
        inspection = self.api("POST", FLEET + "/inspections", {
            "vehicleId": vehicle["id"], "odometerKm": 1025, "blocksOperation": True, "createWorkOrder": True,
            "items": [{"label": "Brakes", "result": "fail", "notes": "Synthetic acceptance defect"}],
        })
        self.remember("inspectionId", inspection["id"])
        self.remember("workOrderId", inspection["workOrderId"])
        self.check(bool(inspection["workOrderId"]), "Failed inspection creates a linked blocking work order")
        vehicle = self.api("GET", FLEET + "/vehicles/" + self.state["vehicleId"])
        self.check(vehicle["technicalStatus"] != "ready", "Blocking inspection removes vehicle readiness")
        part = self.api("POST", FLEET + "/parts", {
            "sku": "INST-PART-001", "name": "Acceptance brake component", "unitCost": 5, "reorderPoint": 1,
        })
        self.remember("partId", part["id"])
        movement_path = FLEET + "/parts/" + part["id"] + "/movements"
        self.api("POST", movement_path, {"type": "receipt", "quantity": 3, "reason": "Acceptance receipt"})
        part = self.api("POST", movement_path, {"type": "issue", "quantity": 1,
                        "workOrderId": inspection["workOrderId"], "reason": "Acceptance repair"})
        self.check(part["quantity"] == 2, "Stock receipt and work-order issue preserve the quantity")
        orders = self.api("GET", FLEET + "/work-orders?vehicleId=" + vehicle["id"])
        order = next(item for item in orders["items"] if item["id"] == inspection["workOrderId"])
        order_path = FLEET + "/work-orders/" + order["id"]
        order = self.api("POST", order_path + "/start", {"revision": order["revision"]})
        order = self.api("POST", order_path + "/complete", {
            "revision": order["revision"], "actualCost": 20, "odometerKm": 1025, "safetyCheckPassed": True,
            "notes": "Synthetic repair completed and safety-checked",
        })
        self.check(order["status"] == "completed", "Repair completion requires and records a safety check")
        fuel = self.api("POST", FLEET + "/fuel-entries", {
            "vehicleId": vehicle["id"], "filledOnUtc": datetime.now(timezone.utc).isoformat(),
            "odometerKm": 1025, "litres": 30, "totalCost": 12, "fuelType": "petrol",
            "station": "Acceptance local station",
        })
        self.remember("fuelEntryId", fuel["id"])
        plan = self.api("POST", FLEET + "/service-plans", {
            "vehicleId": vehicle["id"], "name": "Next service", "dueOdometerKm": 2000,
            "dueDate": (today + timedelta(days=90)).isoformat(),
        })
        self.remember("servicePlanId", plan["id"])
        self.remember("reportFrom", (today - timedelta(days=1)).isoformat())
        self.remember("reportTo", (today + timedelta(days=1)).isoformat())

    def create_competitive_operations(self) -> None:
        """Exercise persisted competitive workflows, including the real scheduled job."""
        vehicle_id = self.state["vehicleId"]
        today = datetime.now(ZoneInfo("Asia/Muscat")).date()
        expense_body = {
            "vehicleId": vehicle_id, "category": "insurance", "incurredOn": today.isoformat(),
            "amount": 120, "currency": "OMR", "vendor": "Acceptance insurance",
            "reference": "INST-EXPENSE-001", "notes": "Recorded expense acceptance",
        }
        expense = self.api("POST", FLEET + "/expenses", expense_body)
        self.remember("expenseId", expense["id"])
        stale_body = {**expense_body, "amount": 125, "revision": expense["revision"]}
        expense = self.api("PUT", FLEET + "/expenses/" + expense["id"], stale_body)
        self.check(expense["amount"] == 125 and expense["revision"] > stale_body["revision"],
                   "Expense creation and revision-checked correction persist")
        self.api("PUT", FLEET + "/expenses/" + expense["id"], stale_body, expected=409)
        self.api("POST", FLEET + "/expenses", {**expense_body, "currency": "USD"}, expected=400)
        self.api("POST", FLEET + "/expenses", {**expense_body, "category": "fuel"}, expected=400)
        self.check(True, "Expenses reject stale edits, foreign currency and duplicate fuel categories")
        warranty = self.api("POST", FLEET + "/warranties", {
            "scope": "vehicle", "vehicleId": vehicle_id, "provider": "Acceptance warranty",
            "title": "Vehicle coverage", "startsOn": today.isoformat(),
            "expiresOn": (today + timedelta(days=365)).isoformat(),
            "odometerLimitKm": 2000, "warningKm": 100, "policyReference": "INST-WARRANTY-001",
        })
        self.remember("vehicleWarrantyId", warranty["id"])
        self.check(warranty["status"] == "active" and warranty["remainingKm"] == 975,
                   "Vehicle warranty derives active coverage from date and actual odometer")
        part_warranty = self.api("POST", FLEET + "/warranties", {
            "scope": "part", "partId": self.state["partId"], "vehicleId": vehicle_id,
            "provider": "Acceptance component supplier", "title": "Component coverage",
            "startsOn": today.isoformat(), "expiresOn": (today + timedelta(days=10)).isoformat(),
        })
        self.remember("partWarrantyId", part_warranty["id"])
        self.check(part_warranty["status"] == "expiring" and part_warranty["partSku"] == "INST-PART-001"
                   and "date-expiring" in part_warranty["warnings"],
                   "Part warranty warns before expiry and preserves the component link")
        rules = FLEET + "/maintenance-rules"
        rule = self.api("POST", rules, {
            "vehicleId": vehicle_id, "name": "Recurring installed preventive service",
            "intervalDays": 30, "intervalKm": 500, "intervalEngineHours": 25,
            "nextDueDate": today.isoformat(), "nextDueOdometerKm": 1025, "nextDueEngineHours": 0,
            "priority": "high", "blocksOperation": False,
        })
        self.remember("maintenanceRuleId", rule["id"])
        self.check(len(rule["dueReasons"]) == 3, "Recurring maintenance evaluates date, distance and engine hours")
        # The real scheduled job may win the race. Assert durable uniqueness instead
        # of requiring any particular request to be the creator.
        with ThreadPoolExecutor(max_workers=3) as executor:
            futures = [executor.submit(self.api, "POST", rules + "/run-due", {"vehicleId": vehicle_id})
                       for _ in range(3)]
            for future in futures:
                future.result()
        rule = self.api("GET", rules + "/" + rule["id"])
        self.check(rule["generatedCount"] == 1 and bool(rule["activeWorkOrderId"]),
                   "Concurrent preventive-maintenance scans create exactly one active work order")
        self.remember("recurringWorkOrderId", rule["activeWorkOrderId"])
        self.complete_generated_order(rule["activeWorkOrderId"], 8, require_hours=True)
        rule = self.api("GET", rules + "/" + rule["id"])
        completed_date = datetime.fromisoformat(rule["lastCompletedOnUtc"].replace("Z", "+00:00"))
        completed_date = completed_date.astimezone(ZoneInfo("Asia/Muscat")).date()
        self.check(rule["activeWorkOrderId"] is None and rule["nextDueOdometerKm"] == 1525
                   and rule["nextDueEngineHours"] == 35
                   and rule["nextDueDate"] == (completed_date + timedelta(days=30)).isoformat(),
                   "Completed maintenance advances all recurrence thresholds from the actual readings")
        rule = self.api("POST", rules + "/" + rule["id"] + "/pause", {"revision": rule["revision"]})
        self.check(not rule["enabled"], "Preventive maintenance can be paused with revision protection")
        rule = self.api("POST", rules + "/" + rule["id"] + "/resume", {"revision": rule["revision"]})
        self.check(rule["enabled"], "Preventive maintenance can resume without losing the next cycle")
        # No run-due call follows this creation: only the registered Hangfire
        # recurring job is allowed to create the second order.
        scheduled = self.api("POST", rules, {
            "vehicleId": vehicle_id, "name": "Scheduled background acceptance",
            "intervalDays": 2, "nextDueDate": today.isoformat(), "blocksOperation": False,
        })
        self.remember("scheduledMaintenanceRuleId", scheduled["id"])
        print("WAIT Registered maintenance scheduler (five-minute cadence)", flush=True)
        deadline = time.monotonic() + 420
        while time.monotonic() < deadline:
            scheduled = self.api("GET", rules + "/" + scheduled["id"])
            if scheduled["activeWorkOrderId"]:
                break
            time.sleep(5)
        self.check(scheduled["generatedCount"] == 1 and bool(scheduled["activeWorkOrderId"]),
                   "Registered background scheduler creates due maintenance without a manual API trigger")
        self.remember("scheduledWorkOrderId", scheduled["activeWorkOrderId"])
        self.complete_generated_order(scheduled["activeWorkOrderId"], 0, require_hours=False)
        self.remember("maintenanceCost", 28)
        self.remember("totalRecordedCost", 165)
        self.remember("expectedEngineHours", 10)
        self.remember("competitiveOperations", True)

    def complete_generated_order(self, order_id: str, cost: int, *, require_hours: bool) -> None:
        orders = self.api("GET", FLEET + "/work-orders?vehicleId=" + self.state["vehicleId"] + "&pageSize=200")
        order = next((item for item in orders["items"] if item["id"] == order_id), None)
        self.check(order is not None, "Generated maintenance is visible as an operational work order")
        path = FLEET + "/work-orders/" + order_id
        order = self.api("POST", path + "/start", {"revision": order["revision"]})
        body = {"revision": order["revision"], "actualCost": cost, "odometerKm": 1025,
                "safetyCheckPassed": True, "notes": "Completed installed preventive service"}
        if require_hours:
            self.api("POST", path + "/complete", body, expected=400)
            self.check(True, "Hour-based recurrence requires a measured engine-hours reading at completion")
            body["engineHours"] = 10
        order = self.api("POST", path + "/complete", body)
        self.check(order["status"] == "completed", "Generated maintenance completes through the normal work-order workflow")

    def verify_competitive_records(self) -> None:
        self.check(self.state.get("competitiveOperations") is True, "Competitive workflow acceptance was completed")
        expense = self.api("GET", FLEET + "/expenses/" + self.state["expenseId"])
        self.check(expense["amount"] == 125 and expense["currency"] == "OMR"
                   and expense["category"] == "insurance", "Corrected expense and its currency survive recovery")
        for key, status in (("vehicleWarrantyId", "active"), ("partWarrantyId", "expiring")):
            warranty = self.api("GET", FLEET + "/warranties/" + self.state[key])
            self.check(warranty["status"] == status, "Warranty coverage survives recovery: " + key)
        rule = self.api("GET", FLEET + "/maintenance-rules/" + self.state["maintenanceRuleId"])
        self.check(rule["enabled"] and rule["activeWorkOrderId"] is None and rule["generatedCount"] == 1
                   and rule["nextDueOdometerKm"] == 1525 and rule["nextDueEngineHours"] == 35,
                   "Recurring cycle progress and thresholds survive recovery without duplicate work")
        scheduled = self.api("GET", FLEET + "/maintenance-rules/" + self.state["scheduledMaintenanceRuleId"])
        self.check(scheduled["activeWorkOrderId"] is None and scheduled["generatedCount"] == 1,
                   "Background-generated maintenance remains completed after recovery and restart")
        query = urllib.parse.urlencode({"from": self.state["reportFrom"], "to": self.state["reportTo"],
                                      "vehicleId": self.state["vehicleId"]})
        costs = self.api("GET", FLEET + "/cost-summary?" + query)
        self.check(costs["currency"] == "OMR" and costs["fuelCost"] == 12 and costs["maintenanceCost"] == 28
                   and costs["additionalExpenseCost"] == 125 and costs["totalCost"] == 165
                   and costs["distanceKm"] == 25 and costs["costPerKm"] == 6.6,
                   "Recorded cost summary combines fuel, completed maintenance and expenses once")
        self.check(len(costs["vehicles"]) == 1 and costs["vehicles"][0]["totalCost"] == 165,
                   "Per-vehicle recorded costs reconcile with the filtered workspace total")
        for collection, key in (("expenses", "expenseId"), ("warranties", "vehicleWarrantyId"),
                                ("maintenance-rules", "maintenanceRuleId")):
            self.api("GET", FLEET + "/" + collection + "/" + self.state[key],
                     token=self.root_token, tenant="root", expected=404)
        self.check(True, "Tenant boundary protects expenses, warranties and recurring maintenance")

    def object_request(self, method: str, url: str, *, data=None, headers=None):
        parsed = urllib.parse.urlsplit(url)
        # Only S3 locations on the local acceptance host are permitted. In particular,
        # no API bearer is ever copied to an S3 request.
        local_origin(urllib.parse.urlunsplit((parsed.scheme, parsed.netloc, "", "", "")), "Object URL")
        return request(method, url, data=data, headers=headers)

    def create_files(self) -> None:
        files = {}
        self.remember("files", files)
        for visibility in ("Private", "Public"):
            content = ("Ghayl Fleet installed acceptance — " + visibility + "\n" + secrets.token_hex(16) + "\n").encode("utf-8")
            upload = self.api("POST", FILES + "/upload-url", {
                "ownerType": "MyFiles", "ownerId": None, "fileName": "installed-" + visibility.lower() + ".txt",
                "contentType": "text/plain", "sizeBytes": len(content), "visibility": visibility, "category": "Document",
            })
            status, _ = self.object_request("PUT", upload["uploadUrl"], data=content, headers=upload["requiredHeaders"])
            self.check(status == 200, visibility + " file bytes upload through the real S3 presigned URL")
            asset = self.api("POST", FILES + "/" + upload["fileAssetId"] + "/finalize")
            self.check(asset["status"] == "Available" and asset["sizeBytes"] == len(content)
                       and asset["visibility"] == visibility, visibility + " upload finalizes with verified object metadata")
            files[visibility.lower()] = {"id": asset["id"], "size": len(content),
                                         "sha256": hashlib.sha256(content).hexdigest()}
            self.remember("files", files)

    def verify_files(self) -> None:
        for visibility, stored in self.state["files"].items():
            asset_path = FILES + "/" + stored["id"]
            asset = self.api("GET", asset_path)
            self.check(asset["status"] == "Available" and asset["sizeBytes"] == stored["size"],
                       visibility.title() + " file metadata survives installation or recovery")
            download = self.api("GET", asset_path + "/url")
            signed = urllib.parse.urlsplit(download["url"])
            self.check("x-amz-signature" in signed.query.lower(), visibility.title() + " file download is presigned")
            status, body = self.object_request("GET", download["url"])
            self.check(status == 200 and isinstance(body, bytes) and hashlib.sha256(body).hexdigest() == stored["sha256"],
                       visibility.title() + " file download matches the original bytes")
            if visibility == "private":
                self.api("GET", asset_path, token="", expected=401)
                self.api("GET", asset_path + "/url", token="", expected=401)
                self.check(True, "Anonymous callers cannot read private file metadata or mint its download URL")
                unsigned = urllib.parse.urlunsplit((signed.scheme, signed.netloc, signed.path, "", ""))
                status, _ = self.object_request("GET", unsigned)
                self.check(status in {403, 404} and "/private/" in signed.path and not asset.get("publicUrl"),
                           "Private object bytes are denied without the S3 signature")
                self.api("GET", asset_path, token=self.root_token, tenant="root", expected=404)
                self.check(True, "Another tenant cannot read private file metadata")
            else:
                url = asset.get("publicUrl") or ""
                parsed = urllib.parse.urlsplit(url)
                self.check(bool(url) and "/public/" in parsed.path and not parsed.query,
                           "Public file has a durable unsigned URL")
                status, body = self.object_request("GET", url)
                self.check(status == 200 and isinstance(body, bytes) and hashlib.sha256(body).hexdigest() == stored["sha256"],
                           "Public object bytes remain anonymously readable through the public-only policy")

    def capture_reset_email(self) -> None:
        # Mailpit v1.34.1 API: server/ui/api/v1/openapi.json in axllent/mailpit.
        status, before = request("GET", self.mailpit + "/api/v1/messages?limit=200")
        self.check(status == 200 and isinstance(before, dict), "Local Mailpit inbox is reachable")
        known = {item["ID"] for item in before["messages"]}
        self.api("POST", IDENTITY + "/forgot-password", {"email": ADMIN_EMAIL}, token="", origin=True)
        deadline = time.monotonic() + self.args.timeout
        while time.monotonic() < deadline:
            status, mailbox = request("GET", self.mailpit + "/api/v1/messages?limit=200")
            if status != 200 or not isinstance(mailbox, dict):
                raise AcceptanceFailure("Local Mailpit message listing failed")
            for summary in mailbox["messages"]:
                if summary["ID"] in known or not any(item.get("Address") == ADMIN_EMAIL for item in summary.get("To", [])):
                    continue
                status, message = request("GET", self.mailpit + "/api/v1/message/" + urllib.parse.quote(summary["ID"], safe=""))
                if status != 200 or not isinstance(message, dict):
                    raise AcceptanceFailure("Local Mailpit message retrieval failed")
                text = html.unescape(message.get("Text", "") + "\n" + message.get("HTML", ""))
                for candidate in re.findall(r"https?://[^\s<>\"']+", text):
                    parsed = urllib.parse.urlsplit(candidate)
                    query = urllib.parse.parse_qs(parsed.query)
                    if (parsed.path == "/reset-password" and query.get("email") == [ADMIN_EMAIL]
                            and query.get("tenant") == [TENANT] and query.get("token")):
                        origin = urllib.parse.urlunsplit((parsed.scheme, parsed.netloc, "", "", ""))
                        self.check(origin == self.frontend, "SMTP reset link uses the configured frontend origin and tenant")
                        self.remember("preBackupResetToken", query["token"][0])
                        self.check(True, "Application password-reset email is delivered through SMTP into local Mailpit")
                        return
            time.sleep(1)
        raise AcceptanceFailure("Password-reset email was not received in local Mailpit before the deadline")

    def verify_records(self) -> None:
        vehicle_id = self.state["vehicleId"]
        vehicle = self.api("GET", FLEET + "/vehicles/" + vehicle_id)
        self.check(vehicle["code"] == "INST-API-001" and vehicle["odometerKm"] == 1025
                   and vehicle["technicalStatus"] == "ready"
                   and vehicle["engineHours"] == self.state["expectedEngineHours"],
                   "Vehicle identity, odometer, engine hours and repaired readiness persist")
        expectations = (
            ("drivers", "driverId", "licenseNumber", "INST-LICENCE-001"),
            ("trips", "tripId", "status", "completed"),
            ("work-orders", "workOrderId", "status", "completed"),
            ("inspections", "inspectionId", "workOrderId", self.state["workOrderId"]),
            ("fuel-entries", "fuelEntryId", "totalCost", 12),
            ("parts", "partId", "quantity", 2),
            ("service-plans", "servicePlanId", "dueOdometerKm", 2000),
        )
        for collection, id_key, field, expected in expectations:
            page = self.api("GET", FLEET + "/" + collection + "?pageSize=200")
            matches = [item for item in page["items"] if item["id"] == self.state[id_key]]
            self.check(len(matches) == 1 and matches[0][field] == expected,
                       "Persisted operational record: " + collection)
        movements = self.api("GET", FLEET + "/parts/" + self.state["partId"] + "/movements")
        self.check(movements["totalCount"] == 2, "Inventory movement history is preserved")
        settings = self.api("GET", FLEET + "/settings")
        self.check(settings["mode"] == "personal" and settings["currency"] == "OMR"
                   and settings["workspaceName"] == "Installed acceptance fleet", "Workspace configuration is preserved")
        report = self.api("GET", FLEET + "/reports?from=" + self.state["reportFrom"] + "&to=" + self.state["reportTo"])
        self.check(report["completedTrips"] == 1 and report["distanceKm"] == 25 and report["fuelLitres"] == 30
                   and report["fuelCost"] == 12 and report["maintenanceCost"] == self.state["maintenanceCost"],
                   "Cost and distance report is derived from the persisted operational records")
        self.api("GET", FLEET + "/vehicles/" + vehicle_id, token=self.root_token, tenant="root", expected=404)
        self.check(True, "Tenant boundary protects operational records after installation or recovery")
        self.verify_competitive_records()
        self.verify_files()

    def verify(self, recovery: bool) -> None:
        self.state = read_private(self.state_path)
        self.token = self.login(self.state["email"], self.state["password"], TENANT)
        self.check(True, "Existing tenant administrator credentials remain valid")
        self.verify_records()
        if recovery:
            if self.state.get("recovered") or not self.state.get("preBackupResetToken"):
                raise AcceptanceFailure("Recovery requires an unused password-reset token captured before backup")
            old_password = self.state["password"]
            new_password = secrets.token_urlsafe(30) + "bB2!"
            self.api("POST", IDENTITY + "/reset-password", {
                "email": ADMIN_EMAIL, "password": new_password, "token": self.state["preBackupResetToken"],
            }, token="")
            self.token = self.login(ADMIN_EMAIL, new_password, TENANT)
            self.api("POST", IDENTITY + "/token/issue", {"email": ADMIN_EMAIL, "password": old_password},
                     token="", expected=401)
            self.check(True, "Restored Data Protection keys accept the reset token issued before backup")
            self.check(True, "Password reset enables new credentials and rejects the previous password")
            self.state.update(password=new_password, recovered=True)
            self.state.pop("preBackupResetToken", None)
            write_private(self.state_path, self.state)
            self.verify_files()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--phase", choices=("install", "verify", "recovery"), default="install")
    parser.add_argument("--base-url", default=os.environ.get("FLEET_ACCEPTANCE_API_URL", "http://127.0.0.1:8080"))
    parser.add_argument("--mailpit-url", default=os.environ.get("FLEET_ACCEPTANCE_MAILPIT_URL", "http://127.0.0.1:8025"))
    parser.add_argument("--frontend-origin", default=os.environ.get("FLEET_ACCEPTANCE_DASHBOARD_URL", "http://127.0.0.1:8082"))
    parser.add_argument("--state-file", required=True, help="Private mode-0600 state; never upload as evidence")
    parser.add_argument("--evidence", required=True, help="Sanitized JSON safe to upload")
    parser.add_argument("--timeout", type=int, default=180)
    args = parser.parse_args()
    os.umask(0o077)
    acceptance = None
    failure = None
    try:
        acceptance = Acceptance(args)
        acceptance.startup()
        if args.phase == "install":
            acceptance.install()
        else:
            acceptance.verify(recovery=args.phase == "recovery")
    except AcceptanceFailure as error:
        failure = str(error)
    except (Exception, KeyboardInterrupt) as error:
        # Unexpected errors must not disclose response payloads, URLs or secrets.
        failure = type(error).__name__ + " during installed acceptance"
    if failure:
        print("FAIL " + failure, flush=True)
    evidence = {"completedAtUtc": datetime.now(timezone.utc).isoformat(), "phase": args.phase,
                "passed": failure is None, "checks": acceptance.checks if acceptance else [],
                "failure": failure, "tenant": TENANT,
                "scope": "Already running Production Compose installation; real HTTP, S3 object bytes and local SMTP."}
    destination = Path(args.evidence).resolve()
    if destination == Path(args.state_file).resolve():
        return 1
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(json.dumps(evidence, indent=2) + "\n", encoding="utf-8")
    return 0 if failure is None else 1


if __name__ == "__main__":
    raise SystemExit(main())
