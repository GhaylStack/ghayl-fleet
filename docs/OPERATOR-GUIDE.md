# Fleet operator guide · دليل التشغيل

## First workspace

Use the workspace identifier and account supplied by your administrator to sign in to Dashboard. A new installation first creates that workspace through [Admin](OPERATIONS.md#create-the-first-workspace); the root platform account belongs in Admin.

Choose Personal, Team or Organization. Confirm currency, time zone and units before importing data. Personal use may omit driver assignment and approvals; shared teams can require them. Organizational units are optional for simple workspaces. Tenant isolation always remains active.

ابدأ من الإعدادات وحدد نمط الاستخدام والعملة والمنطقة الزمنية ووحدة المسافة. أضف مركبة واحدة وجرّب دورة تشغيلها كاملة قبل استيراد بقية البيانات. لا تحتاج إدارة مركبتك الشخصية إلى هيكل إداري كامل.

## Vehicles and people

Use a unique internal code and registration for every vehicle. Ownership, current assignment, technical readiness and booking availability describe different facts. Keep registration, insurance and driver-license dates current.

Review CSV rows before import. Fix errors before submitting. The server validates the entire batch before saving. CSV export follows the user's scope and escapes spreadsheet formula prefixes.

A QR code opens the authenticated vehicle record. It is a shortcut, not a public access token. Grant access through roles; never put credentials in a QR code.

## Journeys and assignments

Create a journey with start/end time. Obtain approval when required and allocate a vehicle and driver according to policy. The server checks overlapping reservations and readiness. A vehicle that becomes unsafe can be blocked at departure even if previously scheduled.

Enter actual odometer readings at start and completion. Temporary assignment records custody and dates without changing ownership. Return it when custody ends.

عند رفض الحجز، راجع السبب: تعارض زمني، مركبة غير جاهزة، سائق غير متاح أو مستند منتهي وفق سياسة مساحة العمل. صحح السبب ثم أعد المحاولة.

## Inspection and maintenance

Record pass, fail and not-applicable checks honestly. Follow actionable defects through the linked work order. Closing an order must reflect actual completed work and the appropriate technical decision.

Set service thresholds by date, odometer or engine hours. Record completion and review overdue items before allocation.

## Fuel, parts and cost

Read the unit labels. Persistence uses kilometres and litres, with configured presentation conversion. Enter actual quantities and costs; sensor and fuel-card feeds are not connected automatically.

Use receipts, issues, returns and justified adjustments to retain stock history. Link issues to work orders where applicable. Concurrent updates must not produce negative inventory. Reports reflect recorded costs in the selected period and workspace currency.

## Access and corrections

An administrator grants Fleet permissions and organizational scope. If a record is absent, check the active workspace and your scope before recreating it. On a revision conflict, reload the record, review the intervening change and reapply the intended edit.

Do not put real records in demo tenants or share account credentials. Report suspected unauthorized access privately as described in SECURITY.md.
