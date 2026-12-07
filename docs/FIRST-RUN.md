# First run · التشغيل الأول

**شغّل Fleet محليًا من نسخة المشروع الكاملة.** تحتاج إلى Docker يعمل بوضع حاويات Linux؛ أدوات بناء التطبيق تعمل داخل الحاويات، ولا يلزم تثبيت .NET أو Node.js أو Python على جهازك لهذا المسار.

**Run Fleet locally from a complete source archive or private checkout.** Docker with Linux containers is the prerequisite. The containers provide the build tools; this path does not require a host .NET SDK, Node.js or Python installation.

المستودع خاص. هذه الخطوات للتجربة على جهازك عبر `HTTP localhost`؛ نشر الإنتاج له [دليل مستقل](OPERATIONS.md).

The repository remains private. These steps configure an evaluation on your computer over `HTTP localhost`; use the separate [operations guide](OPERATIONS.md) for production.

## 1. Prepare · التجهيز

- ثبّت وشغّل Docker Desktop على Windows أو macOS، أو Docker Engine مع إضافة Compose على Linux. استخدم حاويات Linux. / Install and start Docker Desktop on Windows/macOS, or Docker Engine with the Compose plugin on Linux. Use Linux containers.
- فك ضغط **المشروع كاملًا**، ثم افتح الطرفية في المجلد الذي يحتوي `README.md` و`deploy`. لا تحتاج نسخة ZIP إلى Git. / Extract the **complete project**, then open a terminal in the folder containing `README.md` and `deploy`. A source ZIP does not require Git.
- يحتاج البناء الأول إلى الإنترنت لتنزيل الصور والحزم، وتختلف مدته باختلاف الجهاز والاتصال. / The first build needs internet access for images and packages; its duration depends on your machine and connection.

### Linux / macOS

```sh
cd deploy/docker
sh setup.sh --non-interactive
```

### Windows — one command · أمر واحد

من المجلد الرئيسي للمشروع بعد فك الضغط، شغّل `run-local.cmd`، أو `powershell -NoProfile -File run-local.ps1`. يجمع الأمران إعداد `.env` والتشغيل عبر Docker Compose؛ لا حاجة لتكرار أوامر القسم الثاني عند نجاحهما، لكن **تحقّق من جاهزية الخدمات** قبل تسجيل الدخول. عند إعادة التشغيل، استخدم `run-local.cmd -NoBuild` لتجنب إعادة بناء الصور.

From the extracted project root, run `run-local.cmd` or `powershell -NoProfile -File run-local.ps1`. These combine private setup and Compose startup. If the command succeeds, skip the duplicate startup command in section 2, but **check service health** before signing in. Use `run-local.cmd -NoBuild` to reuse built images.

يتطلب مسار Windows المحلي اتصال Docker Desktop عبر قناة Windows المحلية (named pipe)، ويرفض اتصال SSH أو TCP البعيد وسياق Docker غير القابل للتحقق. اختر محرك Linux المحلي وأزل أي تعارض في `DOCKER_HOST` أو `DOCKER_CONTEXT` من جلسة الطرفية؛ لا تغيّر إعدادات نشر الإنتاج. / The local Windows path requires a verified local Docker Desktop named pipe and refuses remote SSH/TCP endpoints or unverifiable contexts. Select the local Linux engine and clear conflicting `DOCKER_HOST` or `DOCKER_CONTEXT` in your current shell. Use the operations guide for remote deployment.

للتجهيز فقط دون تشغيل الحاويات / For configuration only, without starting containers:

```powershell
powershell -NoProfile -File deploy/docker/setup.ps1 -NonInteractive
```

يفحص المشغّل Windows مواضع Docker Desktop المعروفة إن كان `docker.exe` غير ظاهر في PATH، لكنه لا يتجاوز فحص عمل الخدمة ولا يتحوّل تلقائيًا إلى حاويات Windows. الأمر المختصر يقبل العناوين المحلية فقط؛ لنشر الخدمات على الشبكة راجع دليل العمليات.

If device policy blocks the script, follow your organization's script-trust policy or administrator's guidance. The convenience launcher accepts loopback HTTP origins only; use the operations guide for remote or production deployment. Compose gives inherited shell variables precedence over the environment file. The launcher also validates resolved service port bindings and browser origins before startup. The resolved published TCP ports of API, Admin, Dashboard and RustFS must also match the ports in their saved URLs. If an inherited override conflicts with local configuration, remove it in the current shell and retry; the launcher does not replace your configuration.

يتحقق المشغّل أيضًا من عناوين الربط الفعلية والمنافذ وعناوين الواجهات بعد تطبيق إعدادات Compose. يجب أن تتطابق منافذ TCP المنشورة لخدمات API وAdmin وDashboard وRustFS مع المنافذ الموجودة في عناوينها المحفوظة. إذا تعارضت متغيرات الطرفية مع الإعدادات المحلية، أزل المتغير المتعارض من جلسة الطرفية وأعد التشغيل؛ لا يبدّل المشغّل إعداداتك المحفوظة.

For the Windows convenience launcher, use bare HTTP origins such as `http://localhost:8081` or `http://127.0.0.1:8081`. Credentials, paths (including a trailing slash), query strings, fragments and other loopback addresses are rejected before startup. These restrictions do not change the separate operator deployment procedure.

استخدم مع مشغّل Windows عنوان HTTP محليًا مجردًا مثل `http://localhost:8081` أو `http://127.0.0.1:8081`، دون بيانات دخول أو مسار (حتى الشرطة المائلة الأخيرة) أو معاملات استعلام أو جزء مرجعي. تُرفض عناوين الاسترجاع المحلي الأخرى قبل التشغيل؛ ولا يتغير بذلك مسار النشر المستقل للمشغّلين.

ينشئ السكربت ملف `.env` محليًا بكلمات مرور مختلفة لكل خدمة وعناوين جهازك. لا يعرض كلمات المرور ولا يغيّر ملفًا موجودًا. إذا وجد بيانات تثبيت سابق دون ملف الإعدادات، يطلب استعادة الملف الأصلي. / Setup creates a private `.env` with independent credentials and local URLs. It never prints passwords or replaces an existing file. If an earlier installation has data but its configuration is missing, restore the original file before continuing.

## 2. Start · التشغيل

بعد نجاح التجهيز، نفّذ من `deploy/docker`: / After setup succeeds, run from `deploy/docker`:

```sh
docker compose up -d --build
docker compose ps -a
docker compose logs --tail 80 migrator
```

يجب أن ينتهي `migrator` برمز `0`؛ توقفه بعد النجاح طبيعي. يبدأ التطبيق بعد تجهيز قاعدة البيانات والتخزين. إذا أخفق البناء أو الترحيل، راجع رسالة الخطأ قبل محاولة تسجيل الدخول. / The `migrator` must exit with code `0`; a stopped successful migrator is expected. Application services start after database and storage preparation. Resolve any build or migration failure before signing in.

| الواجهة / Surface | العنوان الافتراضي / Default URL |
| --- | --- |
| الإدارة المركزية / Admin | <http://localhost:8081> |
| لوحة التشغيل / Dashboard | <http://localhost:8082> |
| البريد المحلي / Local mail inbox | <http://localhost:8025> |
| جاهزية API / API readiness | <http://localhost:8080/health/ready> |

تستمع المنافذ المنشورة إلى `127.0.0.1` افتراضيًا. افتح الصفحات على الجهاز الذي يشغّل Docker، واستخدم `localhost` كما هو مضبوط في الإعدادات. / Published ports bind to `127.0.0.1` by default. Open these pages on the Docker host and use the configured `localhost` origins.

## 3. Create your workspace · إنشاء مساحة العمل

1. افتح **Admin**، واستخدم المستأجر `root` والبريد `admin@root.com`. افتح ملف `deploy/docker/.env` في محرر محلي للحصول على قيمة `SEED_ADMIN_PASSWORD`، ثم غيّر كلمة المرور بعد الدخول. لا ترسل ملف الإعدادات لأحد.
2. من إدارة المؤسسات/المستأجرين، أنشئ مساحة عمل بمعرّف مثل `my-fleet`، وبريد وكلمة مرور مستقلين لمسؤولها. انتظر اكتمال تجهيزها بنجاح.
3. افتح **Dashboard**، وأدخل معرّف مساحة العمل وحساب مسؤولها. حساب `root` المركزي مخصص لـAdmin ولا يُسمح له بالدخول إلى Dashboard.
4. افتح **الإعداد الموجّه** في Fleet، واختر الاستخدام الشخصي أو الفريق أو المؤسسة، ثم احفظ العملة والمنطقة الزمنية والوحدات وقواعد اعتماد المهام وتعيين السائق. أضف مركبتك الأولى أو استورد ملف CSV بعد ربط أعمدته ومعاينة الأخطاء؛ مساحة العمل الجديدة لا تحتوي سجلات Fleet تجريبية.

1. Open **Admin** with tenant `root` and email `admin@root.com`. Read `SEED_ADMIN_PASSWORD` from `deploy/docker/.env` in your local editor, then change the password after signing in. Keep the configuration private.
2. In tenant management, create a workspace with an identifier such as `my-fleet` and an independent workspace administrator email/password. Wait for provisioning to complete successfully.
3. Open **Dashboard** and sign in using that workspace identifier and its administrator. The platform `root` SuperAdmin belongs in Admin and is deliberately rejected by Dashboard.
4. Open **guided setup** in Fleet, choose Personal, Team or Organization, then save currency, time zone, units, trip approvals and driver requirements. Add your first vehicle, or map and preview a vehicle CSV before importing it; new workspaces contain no Fleet demo records.

بعد إضافة المركبات، يمكنك إعداد قواعد الصيانة المتكررة وتسجيل المصروفات والضمانات. يشرح [دليل المشغّل](OPERATOR-GUIDE.md) هذه العمليات. تعمل الجدولة الدورية كل خمس دقائق عندما يبقى التطبيق وخدمة المهام قيد التشغيل. / After adding vehicles, configure recurring maintenance and record expenses and warranties as described in the [operator guide](OPERATOR-GUIDE.md). The recurring scan runs every five minutes while the application and its job service remain running.

رسائل التأكيد واستعادة كلمة المرور تصل إلى صندوق Mailpit المحلي، ولا تُرسل إلى البريد الخارجي في هذا الوضع. / Confirmation and password-reset messages go to the local Mailpit inbox; this mode does not deliver external email.

## 4. Pause and resume · الإيقاف والاستئناف

لإيقاف الخدمات مع الاحتفاظ بالإعدادات والبيانات: / To stop services while retaining configuration and data:

```sh
docker compose stop
```

للاستئناف من المجلد نفسه: / To resume from the same directory:

```sh
docker compose up -d
```

إعادة تشغيل سكربت التجهيز تفحص `.env` الموجود ولا تغيّر كلمات مروره. تغيير `SEED_ADMIN_PASSWORD` في الملف بعد إنشاء المستخدم لا يغيّر كلمة مرور حسابه؛ استخدم إعدادات الحساب أو استعادة كلمة المرور. / Rerunning setup validates the existing `.env` without changing its credentials. Changing `SEED_ADMIN_PASSWORD` after the user exists does not change that account's password; use account settings or password recovery.

## If something fails · عند حدوث مشكلة

| المشكلة / Symptom | الإجراء / Action |
| --- | --- |
| Docker غير متاح / Docker unavailable | شغّل Docker وتحقق من `docker info` و`docker compose version`. / Start Docker and verify both commands. |
| منفذ مستخدم / Port already in use | عدّل المنفذ وعنوان الخدمة المقابل معًا في `.env` ثم أعد فحص التجهيز. / Change the port and corresponding service URL together in `.env`, then rerun setup. |
| بيانات موجودة وملف `.env` مفقود / Existing data, missing `.env` | استعد ملف الإعدادات الأصلي؛ لا تولّد اعتمادًا بديلًا لقاعدة موجودة. / Restore the original configuration rather than generating replacement credentials. |
| رفض حساب root في Dashboard / Root rejected by Dashboard | أنشئ مساحة العمل من Admin، ثم استخدم مسؤول المساحة ومعرّفها. / Create a workspace in Admin, then use its administrator and tenant identifier. |
| الترحيل أو جاهزية API يفشلان / Migration or readiness failure | راجع `docker compose ps -a` وسجلات `migrator` و`api` و`postgres`. / Inspect service status and those logs. |

للمنافذ المخصصة والبريد والتخزين والتحديثات، راجع [دليل Docker](../deploy/docker/README.md). لتقييم جاهزية الإصدار، راجع [أدلة التسليم](DELIVERY-STATUS.md)؛ تعليمات التشغيل ليست ادعاءً باجتياز الاختبارات على كل جهاز.

See the [Docker guide](../deploy/docker/README.md) for custom ports, mail, storage and updates. See [delivery evidence](DELIVERY-STATUS.md) for the verified release scope; these instructions do not imply testing on every host platform.
