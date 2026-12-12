# أوامر غيل فليت | Ghayl Fleet CLI

## العربية

من المجلد الذي يحتوي على `g.py` استخدم Python 3.11 أو أحدث. لا تحتاج إلى تثبيت حزم Python. إذا كان أمر بايثون على جهازك `python3` أو `py` فاستخدمه مكان `python`. الأداة اختيارية. يمكنك أيضًا اتّباع [التشغيل الأول](FIRST-RUN.md) دون Python.

| ما الذي تريده؟ | الأمر |
| --- | --- |
| افتح العرض التجريبي في المتصفح دون Docker | `python g.py demo` |
| تحقّق من المتطلبات دون تغيير أي إعداد | `python g.py doctor` |
| ابدأ تثبيتًا محليًا جديدًا | `python g.py run` |
| اعرض المساعدة | `python g.py --help` |

العربية هي اللغة الافتراضية. أضف `--lang en` للإنجليزية. يختار الخيار لغة الأداة والعرض التجريبي. قد تظهر رسائل Docker وأدوات التثبيت بالإنجليزية.

### التشغيل الأول

1. شغّل Docker Desktop في وضع حاويات Linux أو محرك Docker محليًا على Linux مع Compose v2 أو أحدث. يحتاج البناء الأول إلى الإنترنت.
2. نفّذ `python g.py doctor` ثم `python g.py run`. يعمل الفحص دون قراءة محتويات ملف الأسرار أو تشغيل الحاويات. لا تحتاج إلى تثبيت .NET أو Node.js على جهازك.
3. عند تأكيد جاهزية الخادم، افتح [الإدارة](http://localhost:8081). أدخل معرّف الجهة `root` والبريد `admin@root.com`. اقرأ كلمة المرور `SEED_ADMIN_PASSWORD` من ملف `deploy/docker/.env` على جهازك وغيّرها بعد الدخول. لا تشارك الملف.
4. أنشئ مساحة عمل وحساب مدير لها. انتظر اكتمال التجهيز ثم افتح [لوحة المؤسسة](http://localhost:8082) بحساب المدير الجديد. استخدم العناوين التي تطبعها الأداة إذا اختلفت المنافذ.

إذا لم يؤكّد الخادم جاهزيته خلال دقيقة بعد بدء الخدمات، فقد تظل الحاويات تعمل. افتح `deploy/docker` ونفّذ `docker compose ps -a`. يُفترض أن تنتهي خدمتا `migrator` و`rustfs-init` بالرمز صفر. راجع [دليل التشغيل](FIRST-RUN.md) قبل أي محاولة جديدة.

**لديك بيانات سابقة؟** يتوقف أمر التثبيت عند اكتشاف حاويات أو وحدات تخزين للمشروع لمنع ترقية غير مقصودة. احتفظ بملف الإعداد وراجع [الترقية](FIRST-RUN.md#upgrade) و[النسخ الاحتياطي](OPERATIONS.md). لإيقاف الخدمات دون حذف البيانات، نفّذ `docker compose stop` من مجلد `deploy/docker`.

## English

Use Python 3.11 or later from the directory containing `g.py`. No pip packages are required. Substitute `python3` or `py` if needed. The [native first-run instructions](FIRST-RUN.md) also work without Python.

| Goal | Command |
| --- | --- |
| Open the browser demo without Docker | `python g.py demo --lang en` |
| Check prerequisites without changes | `python g.py doctor --lang en` |
| Start a fresh local installation | `python g.py run --lang en` |
| Show help | `python g.py --help --lang en` |

The default is Arabic. Use `--lang ar` or `--lang en` before or after the command. This controls the CLI and demo language. Docker and installer messages may use their own language.

### First run

1. Start Docker Desktop in Linux-container mode or use a local Linux Docker Engine with Compose v2 or newer. The first build needs internet access.
2. Run `doctor` and then `run`. The doctor checks shipped files, local Docker context, Compose and engine type without reading the contents of your secrets file or starting services. The containers provide .NET and Node.js.
3. After API readiness is confirmed, open [Admin](http://localhost:8081). Sign in to tenant `root` as `admin@root.com` using `SEED_ADMIN_PASSWORD` from the private `deploy/docker/.env`. Change it after sign-in. Never share this file.
4. Create a workspace and its administrator. Wait for provisioning, then sign into [Dashboard](http://localhost:8082) with that workspace ID and account. Use the printed URLs for custom ports.

Windows uses the shipped `run-local.cmd`. Linux and WSL2 use `setup.sh --non-interactive` and Docker Compose. The CLI checks effective loopback bindings before starting services. macOS has not been verified. Use the [operations guide](OPERATIONS.md) for remote or production deployments.

If API readiness is unconfirmed after one minute, containers may still be running. In `deploy/docker`, run `docker compose ps -a`. Expect `migrator` and `rustfs-init` to exit with code zero. Check [API readiness](http://localhost:8080/health/ready) and the [first-run guide](FIRST-RUN.md).

**Already installed?** The fresh installer stops when it finds existing project containers or volumes to avoid unplanned migrations. Keep your configuration and follow [upgrade](FIRST-RUN.md#upgrade) and [backup](OPERATIONS.md) instructions. To stop services without deleting data, run `docker compose stop` in `deploy/docker`.

### Offline checks

```sh
python -B -m unittest discover -s tests -p test_g.py
```

The tests simulate browser and Docker operations. Run the platform acceptance checks separately before claiming a full installation.
