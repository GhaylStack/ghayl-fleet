# Driving estimates · تقدير مسافة الرحلة وزمن القيادة

## العربية

خدمة OSRM اختيارية ومحلية. يتضمن الإصدار مقتطف شوارع محدودًا لجزء من مطرح بسلطنة عُمان، وبياناته من ٩ ديسمبر ٢٠٢٦. يحتفظ الحساب بترتيب المحطات. لا يراعي حركة المرور المباشرة أو فترات التوقف أو القيود الخاصة بكل مركبة، ولا يقدم ملاحة أو ترتيبًا أمثل للمحطات. لا يشمل بقية السلطنة. قد تكون بعض الطرق أو القيود ناقصة. تبقى الرحلات اليدوية متاحة دون تشغيل الخدمة.

1. شغّل Fleet أولًا وفق [دليل البدء](../FIRST-RUN.md)، وأنشئ مساحة العمل. يوافق مشغّل التثبيت على نطاق البيانات وحقوقها قبل التفعيل. أضف السطر التالي إلى ملف `deploy/docker/.env` الخاص واستبدل `workspace-a` بمعرّف المساحة الفعلي. افصل المعرّفات المتعددة بفاصلة إن لزم. لا تستخدم نجمة أو عنوان خادم خارجي.
2. نفّذ أوامر Compose أدناه من مجلد `deploy/docker`. احتفظ بخياري الملفين في كل تشغيل أو ترقية. عند تغيير قائمة المساحات أعد إنشاء الخدمتين. يبدأ محرّك التوجيه على عنوان داخلي يخص حاوية API، ولا يحتاج منفذًا منشورًا أو حسابًا أو GPS.
3. افتح **الرحلات والحجوزات ← فتح السجل** بحساب يملك صلاحية التنسيق. اختر رحلة معتمدة أو مجدولة لم تنتهِ، ثم **إدخال المحطات**. اختر مركبة جاهزة للرحلة المعتمدة. تستخدم الرحلة المجدولة مركبتها المحددة. أدخل نقطتين إلى عشرين نقطة ضمن المستطيل المذكور أدناه واضغط **تقدير المسار بهذا الترتيب**. تُعرض المسافة بالأمتار والزمن بالدقائق واسم نسخة البيانات ونسبة المصدر. لا تُحفظ الإحداثيات في السجل. يغلق **إغلاق ومسح** المحرر ويمسح مدخلاته.
4. إن لم يُعثر على مسار فتأكد أن كل نقطة تبعد ١٠٠ متر أو أقل عن طريق متصل متاح للقيادة. راجع صلاحية المساحة وتشغيل المحرّك عند تعذر الخدمة. تجنب تسجيل أجسام الطلبات أو مسارات استدعاء المحرّك في أي وسيط.

## English

Optional OSRM estimates use the included local street network for a **limited part of Mutrah, Oman**. Travel times exclude dwell time and live traffic. The car profile may miss restrictions or closures. Stops retain their supplied order. There is no navigation, GPS requirement, route optimization, external account or remote fallback. Manual dispatch works without routing.

1. Complete [first run](../FIRST-RUN.md) and create a workspace. Review the data rights and coverage below. To opt in, add this line to the private `deploy/docker/.env` with the exact workspace identifier in place of `workspace-a`. Multiple identifiers are comma-separated and case-sensitive. Wildcards are rejected.

```dotenv
FLEET_ROUTING_TENANTS=workspace-a
```

2. From `deploy/docker`, use both Compose files for starts and upgrades. The initial build needs access to the pinned OSRM image. Processing the bundled extract takes place offline. Recreate both API and routing after a policy change. Use the same project name and preserve volumes and credentials.

```sh
docker compose -f docker-compose.yml -f compose.routing.yml up -d --build
docker compose -f docker-compose.yml -f compose.routing.yml ps -a
```

The sidecar shares the API network namespace and listens exclusively on its IPv4 loopback port 5000. It runs as UID 65534 on a read-only filesystem, without Linux capabilities or Docker request logs. Keep access to that namespace restricted, never enable HTTP payload logging or upstream path tracing, and do not expose port 5000. To disable, stop and remove only the routing service with the two files and `rm -s -f routing`, then run `docker compose up -d --force-recreate --no-deps api` using the base file alone.

3. In **Trips → View record**, open an approved or scheduled trip whose end time is in the future. The signed-in dispatcher must hold current Dispatch rights for both trip and vehicle. Impersonation is excluded. Choose **Enter stops**, select a ready vehicle on an approved trip or use its scheduled vehicle, then enter 2–20 points in decimal degrees. **Estimate in this order** returns distance in metres, driving minutes, graph revision and data credit. **Close and clear** discards coordinates. Estimates never alter the schedule, odometer, readiness, or costs. If no connected route exists, confirm each stop is within 100 metres of an accessible road. If unavailable, check the workspace identifier, coverage and sidecar status.

## Coverage and verification · التغطية والتحقق

The operator selects `FleetRouting__Dataset=mutrah-20261209` and `FleetRouting__Tenants` through the override. The API authorizes every stop within latitude 23.607–23.632 and longitude 58.548–58.581. Other datasets and unlisted tenants fail closed. A different region needs a separately reviewed graph, provenance, bounds and labels. Refreshing this snapshot requires rebuilding and updating the pinned data and profile checksums and verifying ordered results. A changed file cannot silently take the old revision.

| Synthetic stop · محطة افتراضية | Latitude · العرض | Longitude · الطول |
|---|---:|---:|
| 1 | 23.6134633 | 58.5587672 |
| 2 | 23.6220651 | 58.5625258 |
| 3 | 23.6215191 | 58.5738074 |

Expected on this snapshot / النتيجة لهذا المقتطف — **5,892.5 m · 378.3 s**. For an off-road test use the first point followed by (23.6319, 58.57). No measurements should be returned.

In a **disposable local workspace** only, set `FLEET_API_URL` to the loopback API origin and supply `FLEET_TENANT`, `FLEET_USER` (workspace admin email) and `FLEET_PASSWORD` securely through the process environment. Run `python scripts/acceptance-routing.py` from the repository root. It creates one synthetic vehicle, driver and scheduled trip for browser verification and checks permissions, revisions, graph output, error states, cache policy and reload. Keep credentials out of scripts, logs and shell history. لا تُشغّل اختبار القبول على بيانات فعلية، فهو ينشئ سجلات اصطناعية تبقى بعد الاختبار.

## Data and attribution · مصدر البيانات وحقوقها

**© [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)**. بيانات الطرق المعدّلة متاحة بموجب [رخصة قواعد البيانات المفتوحة ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). احتفظ بنسبة المصدر والرخصة وقاعدة البيانات المعدّلة عند التوزيع.

The [machine-readable modified street database](../../deploy/docker/routing/mutrah.osm) is offered under [ODbL 1.0](../../deploy/docker/routing/ODbL-1.0.txt). It is separate from the application license. Preserve attribution and provide the derived database or reproducible alterations under the applicable terms when sharing publicly. The [Dockerfile](../../deploy/docker/routing/Dockerfile) reproduces the graph with [OSRM](https://github.com/Project-OSRM/osrm-backend/tree/00338a142ace7c0b92d74c630e230f074296ab30), its bundled car profile and MLD. The engine image is fetched separately.

[OpenStreetMap France](https://download.openstreetmap.fr/extracts/asia/) supplied the Oman extract at sequence 7407011 (2026-12-09 00:50:30 UTC), retrieved 2026-12-10. The rolling upstream file is mutable. Its original SHA-256 was `fddca0f5155099879fa6bf350c229098486395eda74f6f6bfa878f810ed26430`. The shipped extract retains 5,191 nodes, 767 highway ways touching the selected rectangle and eight complete turn restrictions. Whole ways may extend beyond the rectangle. It omits editor metadata and unrelated tags. Its SHA-256 is `a94f1122412d9275aa67dad8014d23a9b8725712be364e8738eacc23585e4985`.
