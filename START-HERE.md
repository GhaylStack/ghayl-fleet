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
| API integration | [Fleet API contract](src/Modules/Fleet/API-CONTRACT.md) |
| Release evidence | [Delivery status](docs/DELIVERY-STATUS.md) |
| Boundaries and pending work | [Known limitations](KNOWN-LIMITATIONS.md) |
| Foundation and attribution | [Upstream](UPSTREAM.md) · [Third-party notices](THIRD-PARTY-NOTICES.md) |

The repository and product site remain private during acceptance. Use authorized repository access to obtain the source.

يبقى المستودع وموقع المنتج خاصّين خلال مرحلة القبول. استخدم صلاحية الوصول إلى المستودع للحصول على المصدر.

## Source ZIP

The source ZIP has one top-level folder. It contains the application and web clients, solution and dependency manifests, launchers and deployment templates, migrations, documentation, site source, and license and attribution files. Sanitized historical receipts and test source travel with the code. Local credentials, build output, downloaded dependencies, runtime data and test results generated on a developer’s machine stay outside the archive.

يحتوي أرشيف المصدر ZIP على مجلد رئيسي واحد يضم التطبيق وواجهات الويب وملفات تعريف الحل والاعتماديات وأدوات التشغيل وقوالب النشر والترحيلات والأدلة ومصدر الموقع وملفات التراخيص ونسب الحقوق. يتضمن الأرشيف سجلات التحقق التاريخية المنقّحة وشيفرة الاختبارات. تبقى بيانات الاعتماد المحلية ومخرجات البناء والاعتماديات المنزّلة وبيانات التشغيل ونتائج الاختبارات المحلية خارج الأرشيف.

To prepare a private review copy, use a clean checkout at the requested revision. Run `git status --porcelain` and proceed when it reports no changes. Use a private output folder outside the checkout and record the full source commit from `git rev-parse HEAD`. The commands below use the repository’s line-ending attributes and a consistent default across operating systems.

لإعداد نسخة خاصة للمراجعة، استخدم نسخة عمل نظيفة عند نقطة Git المطلوبة. شغّل `git status --porcelain` وتابع عند خلو المخرجات من التغييرات. اختر مجلد إخراج خاصًا خارج نسخة العمل وسجّل معرّف Git الكامل الناتج من `git rev-parse HEAD`. تتبع الأوامر أدناه إعدادات نهايات الأسطر الخاصة بالمستودع وتستخدم قيمة افتراضية موحّدة بين أنظمة التشغيل.

**Linux**

```sh
commit=$(git rev-parse HEAD)
zip="../ghayl-fleet-$commit.zip"
git -c core.autocrlf=false -c core.eol=lf archive --format=zip --prefix="ghayl-fleet-$commit/" --output="$zip" "$commit"
sha256sum "$zip"
```

**Windows PowerShell**

```powershell
$commit = git rev-parse HEAD
$zip = "../ghayl-fleet-$commit.zip"
git -c core.autocrlf=false -c core.eol=lf archive --format=zip --prefix="ghayl-fleet-$commit/" --output="$zip" $commit
Get-FileHash -Algorithm SHA256 -LiteralPath $zip
```

Record the ZIP filename and its SHA-256 beside the commit. For an archive you receive, compute its own SHA-256 and compare it with the checksum supplied for that specific file before extracting. A GitHub-generated ZIP may package the same commit differently. On Windows, use a short extraction path you can write to. A deeply nested destination may exceed your ZIP tool’s path limit. Use the first-run guide from the extracted folder and the delivery record for source-specific acceptance results. [First run](docs/FIRST-RUN.md) · [Delivery evidence](docs/DELIVERY-STATUS.md)

سجّل اسم الأرشيف وبصمة SHA-256 بجانب معرّف Git. إذا تسلّمت أرشيفًا، فاحسب بصمته وقارنها بالبصمة المرفقة بذلك الملف قبل فك الضغط. قد يختلف أرشيف GitHub في طريقة تغليف المصدر عند النقطة نفسها. في Windows، اختر مسارًا قصيرًا لفك الضغط لديك صلاحية الكتابة فيه. قد يتجاوز المسار المتداخل حدّ الطول الذي تدعمه أداة فك الضغط. اتبع دليل التشغيل من المجلد المستخرج وراجع سجل التسليم لمعرفة نتائج القبول الخاصة بكل نسخة. [دليل البداية](docs/FIRST-RUN.md) · [أدلة التسليم](docs/DELIVERY-STATUS.md)
