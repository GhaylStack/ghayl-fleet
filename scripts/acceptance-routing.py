"""Run only against a disposable local Fleet installation with Mutrah enabled.

Creates one synthetic vehicle, driver and trip and leaves them for UI verification.
Map data © OpenStreetMap contributors, ODbL 1.0, https://www.openstreetmap.org/copyright
"""
import json
import os
import secrets
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timedelta, timezone


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def check(test, label):
    if not test:
        raise SystemExit("Routing acceptance failed: " + label)


def main():
    parts = urllib.parse.urlsplit(os.environ["FLEET_API_URL"])
    check(parts.scheme in ("http", "https") and parts.hostname in ("127.0.0.1", "::1", "localhost")
          and parts.path in ("", "/") and not parts.query and not parts.fragment
          and parts.username is None and parts.password is None, "loopback origin required")
    origin = parts.scheme + "://" + parts.netloc
    tenant = os.environ["FLEET_TENANT"]
    check(tenant and tenant.lower() != "root", "use a dedicated synthetic workspace")
    client = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())
    token = ""
    fleet = "/api/v1/fleet"

    def call(path, data=None, expected=200, anonymous=False):
        headers = {"tenant": tenant, "Content-Type": "application/json"}
        if token and not anonymous:
            headers["Authorization"] = "Bearer " + token
        request = urllib.request.Request(origin + path, headers=headers,
                                         data=None if data is None else json.dumps(data).encode())
        try:
            result = client.open(request, timeout=30)
        except urllib.error.HTTPError as error:
            result = error
        with result:
            check(result.status == expected, f"{path.rsplit('/', 1)[-1]} returned {result.status}, expected {expected}")
            if path.endswith("route-preview"):
                check("no-store" in result.headers.get("Cache-Control", ""), "route privacy")
            if expected == 200:
                return json.load(result)
        return None

    token = call("/api/v1/identity/token/issue",
                 {"email": os.environ["FLEET_USER"], "password": os.environ["FLEET_PASSWORD"]})["accessToken"]
    coverage = call(fleet + "/trips/route-coverage")
    check(coverage.get("enabled") and coverage.get("dataset") == "mutrah-20261209", "workspace deployment")
    label = secrets.token_hex(4).upper()
    start = datetime.now(timezone.utc) + timedelta(days=1)
    expiry = (start + timedelta(days=365)).date().isoformat()
    vehicle = call(fleet + "/vehicles", {
        "code": "RT-" + label, "registration": "ROUTE-" + label, "make": "Demo", "model": "Route",
        "year": datetime.now(timezone.utc).year, "odometerKm": 1000,
        "registrationExpiry": expiry, "insuranceExpiry": expiry})
    driver = call(fleet + "/drivers", {
        "name": "Demo driver " + label, "licenseNumber": "RT-" + label,
        "licenseCategories": "B", "licenseExpiry": expiry})
    title = "Mutrah demo " + label
    trip = call(fleet + "/trips", {"title": title, "origin": "Mutrah", "destination": "Demo",
                                   "startUtc": start.isoformat(), "endUtc": (start + timedelta(hours=1)).isoformat()})
    path = fleet + "/trips/" + trip["id"]
    if trip["status"] == "pending-approval":
        trip = call(path + "/approve", {"revision": trip["revision"]})
    trip = call(path + "/schedule", {"vehicleId": vehicle["id"], "driverId": driver["id"],
                                     "revision": trip["revision"]})
    vehicle = call(fleet + "/vehicles/" + vehicle["id"])
    preview = path + "/route-preview"
    stops = [{"latitude": 23.6134633, "longitude": 58.5587672},
             {"latitude": 23.6220651, "longitude": 58.5625258},
             {"latitude": 23.6215191, "longitude": 58.5738074}]
    payload = {"vehicleId": vehicle["id"], "vehicleRevision": vehicle["revision"],
               "tripRevision": trip["revision"], "stops": stops}
    call(preview, payload, 401, anonymous=True)
    call(preview, {**payload, "tripRevision": 0}, 409)
    call(preview, {**payload, "origin": "https://invalid.example"}, 400)
    routed = call(preview, payload)
    check(routed.get("status") == "ok" and routed.get("distanceMetres") == 5892.5
          and routed.get("durationSeconds") == 378.3 and routed.get("datasetRevision") == coverage["dataset"]
          and "OpenStreetMap" in routed.get("attribution", ""), "real graph result and attribution")
    for stop, expected in (({"latitude": 23.6319, "longitude": 58.57}, "no-route"),
                           ({"latitude": 0, "longitude": 0}, "unavailable"),
                           ({"latitude": 91, "longitude": 0}, "invalid-stops")):
        negative = call(preview, {**payload, "stops": [stops[0], stop]})
        check(negative.get("status") == expected and negative.get("distanceMetres") is None
              and negative.get("durationSeconds") is None, expected)
    saved = call(fleet + "/trips?vehicleId=" + vehicle["id"])["items"]
    check(len(saved) == 1 and saved[0]["id"] == trip["id"] and saved[0]["status"] == "scheduled"
          and saved[0]["revision"] == trip["revision"] and "stops" not in saved[0], "unchanged trip")
    print(json.dumps({"passed": True, "syntheticTrip": title, "graph": coverage["dataset"],
                      "distanceMetres": routed["distanceMetres"], "durationSeconds": routed["durationSeconds"],
                      "attribution": routed["attribution"], "checks": ["coverage", "schedule", "authentication",
                      "revision", "payload", "ordered estimate", "no route", "outside region", "invalid",
                      "no-store", "reload"]}))


if __name__ == "__main__":
    main()
