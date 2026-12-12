# أجهزة المركبات | Vehicle devices

**Opt in per vehicle.** No inbound device-control API. GPS positions are read on request from Traccar. The OBD-II adapter consumes existing, normalized PID captures. It does not pair with a Bluetooth reader, poll a vehicle, clear codes or issue commands.

**التفعيل لكل مركبة.** تُقرأ المواقع عند الطلب من Traccar. يستورد مهايئ OBD-II قراءات مسجّلة مسبقًا من بوابة محلية. لا يتصل مباشرة بقارئ Bluetooth ولا يرسل أوامر للمركبة أو يمحو الأعطال.

## Operator setup · إعداد مسؤول التشغيل

1. Obtain the owner's consent, scope, retention window and lawful driver attribution separately. Create a dedicated read-only Traccar account restricted to approved devices. Protect server, proxy and provider logs. Fleet's API must reach a literal private HTTPS address or literal loopback address. Container loopback is internal to the API network namespace.
2. Outside the source tree create a private local directory readable by the API UID. Install the override below beside the Compose file as `compose.devices.yml`. Set the host directory and scoped bearer token in the private deployment environment. Keep the same Compose project name and other active overrides.
3. Place one policy below per authorized vehicle. Use actual UUIDs and UTC instants with at most six fractional digits. Replace values atomically on the local filesystem. Choose the exact tenant ID and one stable installation UUID. Never reuse a mapping across workspaces. The policy and source origin are controlled by the deployment operator. Increment revision after any change and issue a new binding when consents or ownership change.
4. Start with `docker compose -f docker-compose.yml -f compose.devices.yml up -d`. An operator with workspace-wide Settings plus current vehicle-owner Manage access checks the link and confirms it on the vehicle details page. Copy the resulting mapping ID and revision into the trusted capture gateway. For GPS only omit diagnostic consent, PIDs and driver. For diagnostics only omit position consent and Traccar origin/token.
5. Choose a lookback and speed threshold, then read the latest batch. Review timestamps, expiry and source. Disconnect and confirm to revoke. Removing a policy immediately prevents new reads. Revoke the old link before replacing policy details. Expired evidence is inaccessible. The tenant automation task deletes up to 500 expired snapshots per run. Keep it active and monitor backlog. Configure retention separately on Traccar, gateway files, logs and backups. Fleet stores no GPS history locally.

احصل على موافقة المالك وحدد مدة الاحتفاظ وربط السائق بشكل منفصل. امنح حساب Traccar حق القراءة فقط للأجهزة المعتمدة. ضع الملفات المحلية خارج مجلد التطبيق، واقصر الوصول عليها. بعد إعداد الملف أدناه افتح تفاصيل المركبة بحساب له صلاحية إعدادات عامة وإدارة نطاق المالك، افحص الربط وأكّده. انقل معرّف الربط وإصداره إلى بوابة الالتقاط. اختر الفترة والسرعة واضغط قراءة الدفعة. تأكد من المصدر والأوقات. افصل الجهاز قبل استبدال الموافقة. تُحجب السجلات المنتهية ويزيل عامل المهام الدورية حتى 500 سجل منتهي في كل دورة. اضبط الاحتفاظ في المزوّد والملفات والنسخ الاحتياطية بصورة مستقلة.

```yaml
services:
  api:
    environment:
      FleetDevices__Directory: /run/fleet-devices
      FleetDevices__TraccarToken: ${FLEET_TRACCAR_TOKEN:-}
    volumes:
      - ${FLEET_DEVICE_DIR:?Set an absolute private directory}:/run/fleet-devices:ro
```

### File contracts · عقود الملفات

`<vehicle-uuid>.policy.json` — synthetic template. Use `device` only for verified hardware. The deployment must restrict write access to authorized staff and the capture gateway must have no ability to edit consent.

```json
{
  "tenant": "workspace-a", "installation": "<uuid>", "vehicle": "<vehicle-uuid>", "device": 41,
  "positionConsent": "<uuid>", "diagnosticConsent": "<uuid>", "retentionPolicy": "<uuid>",
  "retentionHours": 24, "revision": 1, "origin": "synthetic",
  "validFrom": "<UTC-start>", "validUntil": "<UTC-end>",
  "traccarOrigin": "http://127.0.0.1:8082",
  "pids": {"coolantTemperature":true,"engineSpeed":true,"vehicleSpeed":true},
  "troubleCodes":false,
  "driver":{"id":"<driver-uuid>","revision":1,"attribution":"<uuid>","revisionOfConsent":1,
            "from":"<UTC-start>","until":"<UTC-end>"}
}
```

`<vehicle-uuid>.captures.json` — a server-owned, normalized snapshot from the approved reader. Use the unmodified identifiers and mapping returned by Fleet. Supply between 1 and 50 observations in a half-open UTC interval within the last day, after activation and entirely within the requested period. Maximum file size 256 KiB. Set complete only if separate ingestion controls establish full coverage. Do not infer a driver from a trip assignment.

```json
{
  "mappingId":"<mapping-uuid>","mappingRevision":1,"from":"<UTC-start>","until":"<UTC-end>",
  "complete":true,
  "captures":[{
    "tenantId":"workspace-a","installationId":"<uuid>","vehicleId":"<vehicle-uuid>",
    "deviceId":41,"mappingId":"<mapping-uuid>","mappingRevision":1,
    "captureId":"sample-001","eventTime":"<UTC-fix>","providerReceived":"<UTC-received>",
    "readings":[{"pid":"05","value":84,"unit":"degC"},{"pid":"0C","value":810,"unit":"rpm"},
                {"pid":"0D","value":0,"unit":"km/h"}]
  }]
}
```

PID 05 is coolant temperature, 0C is engine speed, 0D is road speed. The adapter uses normalized observations, not raw serial frames. Duplicate identical captures are idempotent. A conflicting identifier stops ingestion. Previously committed observations remain saved and can be retried. A failed batch cannot produce driver attribution. Speed reports require the same active owner unit, matching driver revision and a separate attribution covering the whole batch. Counts are observations above an operator threshold. They cannot establish a violation, duration or safety score.

تعني 05 حرارة سائل التبريد و0C سرعة دوران المحرك و0D سرعة المركبة. لا يكرر الاستيراد القراءة المطابقة. عند تعارض معرّف تتوقف الدفعة وتبقى القراءات التي حُفظت قبل التعارض. لا يظهر تقرير قيادة لدفعة غير مكتملة أو عند غياب دليل مستقل على السائق. لا يدل عدد العينات فوق العتبة على مخالفة أو مدة أو تقييم لسلامة السائق.

[Software-only example · مثال برمجي معزول](../../scripts/acceptance-devices.py) · [Traccar API](https://www.traccar.org/api-reference/)
