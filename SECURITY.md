# Security / الأمن

During private development, report a vulnerability through a private repository issue or the owner's existing private project channel. Include the affected commit, reproducible steps with synthetic data, and the expected permission boundary. Do not include tokens, credentials, personal data or production dumps.

خلال التطوير الخاص، بلّغ عن الثغرة عبر بلاغ في المستودع الخاص أو قناة المشروع الخاصة لدى المالك. اذكر معرّف النسخة المتأثرة وخطوات التحقق باستخدام بيانات اصطناعية وحدود الصلاحيات المتوقعة. أبقِ الرموز وبيانات الاعتماد والبيانات الشخصية ونسخ بيانات الإنتاج خارج البلاغ.

Fleet reuses GhaylStack identity and tenant resolution, and applies resource permissions, organizational scope, revision checks and transactional business rules. Personal mode changes workflow defaults; it never disables authentication or tenant isolation.

يستخدم غيل فليت خدمات الهوية وتحديد مساحة العمل في غيل ستاك، ويطبّق صلاحيات الموارد والنطاق التنظيمي والتحقق من إصدارات السجلات وقواعد العمل ضمن معاملات قاعدة البيانات. يغيّر النمط الشخصي الإعدادات الافتراضية للإجراءات مع استمرار المصادقة وعزل مساحات العمل.

Production needs independent signing keys, database credentials, administrator credentials, mail delivery, allowed origins and storage. Rotate initial administrator credentials after provisioning. Use least-privilege runtime database access and elevated access only for the deployment migrator.

اضبط مفاتيح توقيع وبيانات اعتماد مستقلة لقاعدة البيانات والإدارة في بيئة الإنتاج، واضبط تسليم البريد وأصول الاتصال المسموح بها والتخزين. غيّر بيانات اعتماد الإدارة الأولية بعد التجهيز، وامنح خدمات التشغيل الحد الأدنى من صلاحيات قاعدة البيانات، وخصّص الصلاحيات الأعلى لأداة الترحيل أثناء النشر.

Keep the repository private during acceptance. Store deployment credentials in the target secret manager. [Operations](docs/OPERATIONS.md) · [Delivery evidence](docs/DELIVERY-STATUS.md)

أبقِ المستودع خاصًا خلال القبول. احفظ بيانات اعتماد النشر في مدير الأسرار في البيئة المستهدفة. [العمليات](docs/OPERATIONS.md) · [أدلة التسليم](docs/DELIVERY-STATUS.md)
