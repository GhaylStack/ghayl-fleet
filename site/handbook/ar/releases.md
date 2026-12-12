# التنزيل والتحقق

قارن بصمة أرشيف المصدر بالبصمة المنشورة قبل فكّ الضغط.

## الحصول على الملفات

احفظ [حزمة فليت](https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/ghayl-fleet-v1.1.0.zip) و[ملف البصمات](https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/SHA256SUMS) في مجلد فارغ. يبني Docker تطبيق الويب والخادم من المصدر. راجع [ملاحظات الإصدار](https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.1.0) لمعرفة محتويات الحزمة والفحوص المنفّذة.

## مقارنة البصمة

على ويندوز استخدم PowerShell.

```powershell
Get-FileHash .\ghayl-fleet-v1.1.0.zip -Algorithm SHA256
```

على لينكس أو WSL2 نفّذ الأمر التالي.

```sh
sha256sum ghayl-fleet-v1.1.0.zip
```

قارن النتيجة كاملة بسطر الحزمة في `SHA256SUMS`. هذه بصمة الأرشيف الذي تحقّق منه بناء الدليل.

`e070aa8d06a56f0cd3d2b9f833a78028b0ef4fe204aa4b68ffa7ebe3b78b33cc`

إذا اختلفت القيم فتوقّف وتحقّق من مصدر التنزيل.

## فكّ الضغط بعد التحقق

اختر في ويندوز مسارًا قصيرًا تملك صلاحية الكتابة فيه ونفّذ الأمرين في PowerShell.

```powershell
Expand-Archive .\ghayl-fleet-v1.1.0.zip -DestinationPath .
Set-Location .\ghayl-fleet-v1.1.0
```

على لينكس استخدم حسابًا عاديًا وحافظ على صلاحيات قراءة الملفات داخل الحاوية.

```sh
(umask 022 && unzip ghayl-fleet-v1.1.0.zip)
cd ghayl-fleet-v1.1.0
```

تابع إلى [التشغيل الأول](quickstart.md) أو [ترقية تثبيت قائم](upgrade.md).
