# Start here · ابدأ هنا

Ghayl Fleet serves individuals, teams and organizations. Start with guided setup, add or import your vehicles, and configure recurring maintenance, expenses and warranties. Permissions and tenant boundaries remain enforced in every profile.

غيل فليت لإدارة المركبات والصيانة والتشغيل للأفراد والفرق والمؤسسات. ابدأ بالإعداد الموجّه، وأضف مركباتك أو استوردها، ثم اضبط الصيانة المتكررة والمصروفات والضمانات. تُطبّق الصلاحيات وعزل مساحات العمل في كل نمط تشغيل.

| Need | Guide |
| --- | --- |
| Product overview | [English](README.md) · [العربية](README.ar.md) |
| Download, start and create your first workspace / التشغيل الأول | [First run — Arabic and English](docs/FIRST-RUN.md) |
| Review the source ZIP and its checksum / مراجعة أرشيف المصدر وبصمته | [Source ZIP / أرشيف المصدر](#source-zip) |
| Developer setup | [Development](DEVELOPMENT.md) |
| Installation, backup and upgrades | [Operations](docs/OPERATIONS.md) |
| Everyday work | [Operator guide](docs/OPERATOR-GUIDE.md) |
| Upgrade from v1.0.0 / ترقية النسخة السابقة | [Preserve settings, volumes and backups / حفظ الإعدادات والبيانات](docs/FIRST-RUN.md#upgrade) |
| Optional services / الخدمات الاختيارية | [Integrations / التكاملات](docs/integrations/README.md) |
| API integration | [Fleet API contract](src/Modules/Fleet/API-CONTRACT.md) |
| Release / الإصدار | [v1.1.0](https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.1.0) |
| Boundaries and pending work | [Known limitations](KNOWN-LIMITATIONS.md) |
| Foundation and attribution | [Upstream](UPSTREAM.md) · [Third-party notices](THIRD-PARTY-NOTICES.md) |

**Existing data?** Follow the [upgrade procedure](docs/FIRST-RUN.md#upgrade) before running setup. **لديك بيانات سابقة؟** اتبع [خطوات الترقية](docs/FIRST-RUN.md#upgrade) قبل تشغيل الإعداد.

## Source ZIP

[ghayl-fleet-v1.1.0.zip](https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/ghayl-fleet-v1.1.0.zip) · [SHA256SUMS](https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/SHA256SUMS)

Download both assets into a new directory. Compare the ZIP hash to its entry in `SHA256SUMS`. Stop on a mismatch. Extract as an ordinary user into a new local directory. On Linux or WSL2, use the Linux filesystem and preserve read and directory traversal permissions so the unprivileged container user can read the build inputs.

نزّل الملفين في مجلد جديد. قارن بصمة الأرشيف بالسطر الموافق لاسمه في `SHA256SUMS`، وتوقّف إذا اختلفتا. فكّ الأرشيف بحساب مستخدم عادي. على Linux أو WSL2 استخدم نظام ملفات Linux وحافظ على صلاحيات القراءة وعبور المجلدات ليتمكن مستخدم الحاوية محدود الصلاحيات من قراءة ملفات البناء.

### Linux / WSL2

```sh
sha256sum ghayl-fleet-v1.1.0.zip
```

After a match / بعد تطابق البصمة

```sh
(umask 022 && unzip ghayl-fleet-v1.1.0.zip)
cd ghayl-fleet-v1.1.0
```

### Windows PowerShell

Use a short, writable directory such as `$HOME\Fleet` for both downloads and extraction. Deeply nested paths can exceed the Windows path limit and leave files missing.

استخدم مجلدًا قصير المسار تملك صلاحية الكتابة فيه مثل `$HOME\Fleet` للتنزيل وفك الضغط. قد تتجاوز المسارات المتداخلة حد طول المسار في Windows، فيُفك الأرشيف بصورة ناقصة.

```powershell
Get-FileHash .\ghayl-fleet-v1.1.0.zip -Algorithm SHA256
```

After a match / بعد تطابق البصمة

```powershell
Expand-Archive .\ghayl-fleet-v1.1.0.zip -DestinationPath .
Set-Location .\ghayl-fleet-v1.1.0
```

## Launch · التشغيل

Use the extracted folder as your working directory. On Windows with Docker Desktop, run `.\run-local.cmd`. For Linux or WSL2, use the commands below.

ابدأ من مجلد الإصدار بعد فك الضغط. على Windows مع Docker Desktop شغّل `.\run-local.cmd`. على Linux أو WSL2 استخدم الأوامر التالية.

```sh
cd deploy/docker
sh setup.sh --non-interactive
docker compose up -d --build
docker compose ps -a
```

Continue with [first run](docs/FIRST-RUN.md). Docker builds the services from source. You need internet access on the first build. Keep generated secrets and backups outside shared archives.

تابع [التشغيل الأول](docs/FIRST-RUN.md). يبني Docker الخدمات من المصدر، ويتطلب البناء الأول اتصالًا بالإنترنت. أبقِ الأسرار المولّدة والنسخ الاحتياطية خارج الأرشيفات المشتركة.
