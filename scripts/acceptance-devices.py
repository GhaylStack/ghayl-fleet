"""Disposable host only. Exercise vehicle mapping, local Traccar simulation and read-only OBD data."""
from datetime import datetime, timedelta, timezone
from http.server import BaseHTTPRequestHandler, HTTPServer
import json
import os
from pathlib import Path
import threading
import time
import urllib.error
import urllib.request
import urllib.parse
import uuid


def main():
    env = os.environ
    tenant = env["FLEET_TENANT"]
    origin = env["FLEET_API_URL"]
    parts = urllib.parse.urlsplit(origin)
    if (env.get("MOBILE_FIXTURE_DISPOSABLE") != "1" or tenant == "root" or
            parts.hostname not in {"localhost", "127.0.0.1"} or parts.username or parts.path):
        raise RuntimeError("Use a disposable local tenant and host")
    folder = Path(env["FleetDevices__Directory"])
    token = ""
    def request(path, value):
        headers = {"tenant": tenant, "Content-Type": "application/json"}
        if token:
            headers["Authorization"] = "Bearer " + token
        req = urllib.request.Request(origin + "/api/v1/" + path,
                                     data=json.dumps(value).encode(), headers=headers)
        with urllib.request.urlopen(req, timeout=40) as res:
            if path.startswith("fleet/devices/"):
                assert "no-store" in res.headers.get("Cache-Control", "")
            return json.load(res)

    token = request("identity/token/issue", {"email": env["FLEET_USER"], "password": env["FLEET_PASSWORD"]})["accessToken"]
    def uid():
        return str(uuid.uuid4())
    code = "LAB-" + uid()[:8]
    vehicle = request("fleet/vehicles", dict(code=code, registration=code, make="Demo", model="Sensor",
                                           year=2026, odometerKm=200))
    driver = request("fleet/drivers", dict(name="Synthetic driver", licenseNumber=code, licenseCategories="B",
                                           licenseExpiry="2030-02-02"))
    vid = vehicle["id"]
    path = "fleet/devices/" + vid + "/"
    assert request(path+"status", {})["status"] == "disabled"

    class SimulatedTraccar(BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass
        def do_GET(self):
            if not self.path.startswith("/api/positions?") or self.headers.get("Authorization") != "Bearer " + env["FleetDevices__TraccarToken"]:
                self.send_error(403)
                return
            entry = dict(id=8, deviceId=41, valid=True, latitude=23.61, longitude=58.55,
                         fixTime=last, serverTime=last)
            body = json.dumps([entry, dict(entry, id=7, fixTime=first), entry]).encode()
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
    http = HTTPServer(("127.0.0.1", 0), SimulatedTraccar)
    threading.Thread(target=http.serve_forever, daemon=True).start()
    now = datetime.now(timezone.utc)
    start = (now-timedelta(minutes=5)).isoformat()
    end = (now+timedelta(hours=2)).isoformat()
    policy = dict(tenant=tenant, vehicle=vid, installation=uid(), device=41, positionConsent=uid(),
                  diagnosticConsent=uid(), retentionPolicy=uid(), retentionHours=12, revision=1,
                  validFrom=start, validUntil=end, origin="synthetic", troubleCodes=False,
                  traccarOrigin=f"http://127.0.0.1:{http.server_port}",
                  pids=dict(coolantTemperature=True, engineSpeed=True, vehicleSpeed=True),
                  driver=dict(id=driver["id"], revision=driver["revision"], attribution=uid(),
                              revisionOfConsent=1, **{"from":start, "until":end}))
    policy_path = folder / (vid+".policy.json")
    batch_path = folder / (vid+".captures.json")
    with policy_path.open("x") as fh:
        json.dump(policy, fh)
    binding = request(path+"connect", {})
    assert binding["status"] == "connected"
    binding_args = "?bindingId=" + binding["id"] + "&revision=" + str(binding["revision"])
    def instant():
        time.sleep(.08)
        return datetime.now(timezone.utc).isoformat(timespec="milliseconds")
    first, last, until = instant(), instant(), instant()
    def sample(name, at, speed):
        return dict(tenantId=tenant, installationId=policy["installation"], vehicleId=vid, deviceId=41,
                    mappingRevision=binding["revision"], mappingId=binding["id"], captureId=name, eventTime=at,
                    providerReceived=last, readings=[dict(pid="0D", value=speed, unit="km/h"),
                                                   dict(pid="0C", value=800, unit="rpm")])
    batch = dict(mappingId=binding["id"], mappingRevision=binding["revision"], complete=True,
                 captures=[sample("first",first,0),sample("last",last,81)], **{"from":first,"until":until})
    with batch_path.open("x") as fh:
        json.dump(batch,fh)
    time.sleep(.12)
    for _ in range(2):
        report = request(path+"refresh"+binding_args+"&threshold=80", {})
        print("states",report.get("location"),report.get("ingestion"),(report.get("latest") or {}).get("status"),
              (report.get("speed") or {}).get("status"))
        assert report["origin"] == "synthetic" and len(report["positions"]) == 2
        assert report["ingestion"]=="ok" and report["latest"]["capture"]["eventTimeUtc"]
        speed = report["speed"]["summary"]
        assert speed["reportedCount"]==2 and speed["aboveThresholdCount"]==1
    http.shutdown()
    http.server_close()
    assert request(path+"status", {})["latest"]["capture"]["origin"]=="synthetic"
    assert request(path+"disconnect"+binding_args,{})["status"]=="available"
    assert not request(path+"status", {}).get("latest")
    print("PASS synthetic Traccar duplicates and delay, OBD replay, driver samples, reload and revocation")


if __name__ == "__main__":
    main()
