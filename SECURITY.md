# Security / الأمن

Use GitHub private vulnerability reporting when enabled, or an established confidential channel with the maintainer. Never include vulnerability details in a public issue. Include the affected commit, reproducible steps with synthetic data, and the expected permission boundary. Do not include tokens, credentials, personal data or production dumps.

أبلغ عن الثغرة عبر خدمة الإبلاغ الخاص في GitHub عند تفعيلها، أو عبر قناة سرية مع مسؤول المشروع. لا تنشر تفاصيل الثغرة في بلاغ عام. اذكر معرّف النسخة المتأثرة وخطوات التحقق باستخدام بيانات اصطناعية وحدود الصلاحيات المتوقعة. أبقِ الرموز وبيانات الاعتماد والبيانات الشخصية ونسخ بيانات الإنتاج خارج البلاغ.

Fleet reuses GhaylStack identity and tenant resolution, and applies resource permissions, organizational scope, revision checks and transactional business rules. Personal mode changes workflow defaults; it never disables authentication or tenant isolation.

يستخدم غيل فليت خدمات الهوية وتحديد مساحة العمل في غيل ستاك، ويطبّق صلاحيات الموارد والنطاق التنظيمي والتحقق من إصدارات السجلات وقواعد العمل ضمن معاملات قاعدة البيانات. يغيّر النمط الشخصي الإعدادات الافتراضية للإجراءات مع استمرار المصادقة وعزل مساحات العمل.

Production needs independent signing keys, database credentials, administrator credentials, mail delivery, allowed origins and storage. Rotate initial administrator credentials after provisioning. Use least-privilege runtime database access and elevated access only for the deployment migrator.

اضبط مفاتيح توقيع وبيانات اعتماد مستقلة لقاعدة البيانات والإدارة في بيئة الإنتاج، واضبط تسليم البريد وأصول الاتصال المسموح بها والتخزين. غيّر بيانات اعتماد الإدارة الأولية بعد التجهيز، وامنح خدمات التشغيل الحد الأدنى من صلاحيات قاعدة البيانات، وخصّص الصلاحيات الأعلى لأداة الترحيل أثناء النشر.

Store deployment credentials in the target secret manager. [Operations](docs/OPERATIONS.md)

احفظ بيانات اعتماد النشر في مدير الأسرار في البيئة المستهدفة. [العمليات](docs/OPERATIONS.md)
