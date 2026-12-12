# Fuel-card reconciliation · مطابقة بطاقات الوقود

From Fleet → Fuel entries, choose **Reconcile fuel cards**. Select a local UTF-8 CSV of up to 500 rows and 1 MiB. Use exactly eight distinct columns. Map custom names to the following fields. Use an approved opaque reference, the workspace currency, litres, a timestamp with an explicit UTC offset, and at most three decimal places. Only odometer may be blank. See the local preview before sending the rows for validation. Correct errors in the original file and select it again. Confirm the separate import, select the owning vehicle and load pending transactions. Verify the proposed entry against the fuel register. A missing or ambiguous match can be left pending or explicitly rejected. Open reviewed transactions to undo a link, reopen a rejection or inspect the immutable history. A new decision preserves the preceding ones.

من الأسطول افتح سجلات الوقود ثم **مطابقة بطاقات الوقود**. اختر ملف CSV محليًا بترميز UTF-8 لا يتجاوز ٥٠٠ صف و١ ميبيبايت. اربط الأعمدة الثمانية المختلفة بالحقول أدناه. استخدم مرجع معاملة معتمدًا وعملة مساحة العمل واللترات ووقتًا يحدد فرق التوقيت عن UTC وبحد أقصى ثلاث منازل عشرية. يمكن ترك قيمة العدّاد فقط فارغة. عاين الصفوف محليًا ثم أرسلها للتحقق، وصحّح أي خطأ في الملف الأصلي وأعد اختياره. أكّد الاستيراد ثم اختر المركبة واعرض المعاملات المعلّقة. قارن اقتراح المطابقة بسجل الوقود. اترك الصفوف الملتبسة أو غير المطابقة معلّقة أو ارفضها صراحةً. لفتح قرار سابق أو إلغاء الربط أو مراجعة السجل، اعرض المعاملات التي سبق مراجعتها. تبقى القرارات السابقة محفوظة.

Synthetic format example · مثال اصطناعي

```csv
provider,transactionId,vehicleCode,occurredAt,amount,currency,litres,odometerKm
demo,TX-EXAMPLE,CAR-01,2026-10-02T09:30:00+04:00,3.125,OMR,12,1010
```

The reference source must be approved for the operator's use. Never include card numbers, PINs, personal data or unneeded fields. Local reconciliation needs no external provider account. A provider feed is separate. No matching action creates a cost. The fuel register remains the financial source.

استخدم بيانات يحق لك معالجتها. لا تُضمّن أرقام بطاقات أو أرقامًا سرية أو بيانات شخصية أو حقولًا زائدة. لا تتطلب المطابقة المحلية حساب مزوّد. الربط الآلي بالمزوّد مستقل. لا تُنشئ المطابقة تكلفة، وتبقى سجلات الوقود مصدر الحساب.

## HTTP contract

All operations use POST under the versioned Fleet prefix `/api/v1/fleet/fuel-cards`. Send UTF-8 application/json, no content encoding and no query string. Never upload a file, payment credential, card number or free-text note. The client must show a localized preview and require explicit confirmation for each write. Never promote validation to import or a suggested candidate to a decision automatically.

| Suffix | Input | Success |
| --- | --- | --- |
| /validate | Canonical evidence array, at most 500 rows and 1 MiB | Validated count only |
| /import | Same array, independently validated at write time | Imported count only |
| /pending | `vehicleId`, `limit` (1–50), and `after` (explicit null or the returned cursor), at most 4 KiB | Pending evidence for the selected current owner, excluding provider and transaction references |
| /reviewed | Same bounded vehicle request and cursor as /pending | Approved display fields plus state and sequence of the latest accessible decision |
| /review | Object containing the surrogate evidenceId | Evidence and vehicle revisions, current decision if any, candidate status and at most two scoped entry references |
| /history | `evidenceId` and `beforeSequence` (initially null) | Up to 20 items in descending sequence order with state, action, reason and UTC review time, plus the next beforeSequence cursor or null |
| /decisions | Explicit camel-case review command, at most 4 KiB | Decision ID, sequence, state and any linked fuel entry ID and revision |

Review, history and decision requests have a 4 KiB limit. The command requires evidenceId, evidenceRevision, vehicleRevision, expectedSequence, previousDecisionId (explicit null for the first decision), requestId, action and reason. Supply fuelEntryId and fuelRevision together when linking. Use a distinct request UUID for each action and reuse it only for an identical retry. The service enforces the allowed transitions. An unmatch or correction appends a compensating decision. No operation creates an expense or a fuel entry. The original entry remains the sole cost source.

Every route requires a non-impersonated authenticated user with Fleet Manage. Even if an ordinary policy cache admits the caller, the endpoint filter verifies active Manage before parsing any body. The internal import adapter independently verifies active Manage before reading the body. Import checks current grants again under the tenant lock and checks each distinct owner. Review verifies active Manage, current owner and eligibility before returning evidence or replaying a receipt. Shared null-unit vehicles require active workspace-wide organization authority. Other owners require a live unit grant or current workspace authority over an active unit. Temporary beneficiary access confers no review rights. Review requires evidence and current vehicle to have the same unit. Retired and electric vehicles are ineligible.

Authorization is re-evaluated against the current owner on each operation. A transfer away hides the evidence from both units. Returning to the same owner restores eligibility, subject to current permissions, revisions and vehicle state. Workspace-wide duplicates produce a generic conflict. Do not expose the identity or owner of the conflicting record. The cursor is a position in the selected vehicle's live queue. Each page rechecks the current owner and vehicle revision.

## Revisiting a decision and downloading counts

The Arabic and English workspace can reopen a reviewed record through /review. The reviewed list checks active ownership before and after paging. It includes only the latest decision for each eligible record. A linked entry must still match the vehicle, owner and recorded revision. Reopened records can also appear in the pending list. Neither list is an immutable historical snapshot.

An explicit download repeats /reviewed for the same vehicle and cursor. A denied, unverifiable or changed page produces no file. The CSV gives only the number of matched, rejected and unmatched decisions on that one live page. It contains no transaction rows, identifiers, actors, references, timestamps, amounts or running totals. Each page is independent. Protect local copies under the organization's retention and deletion rules.

Any row-level export needs an approved field list, recipients, purpose, retention period, deletion process and provider rights. This release exports aggregate page counts only.

## Deployment and verification

Keep TLS outside loopback. Require shared sensitive-request handling and metadata-only audit. Disable body capture, query capture, sensitive SQL logging, transparent request decompression and logging of authorization or correlation headers at all external proxies. Limit network and storage access to authorized operators. The service rejects unknown fields and invalid bodies. Never retain raw payment data as evidence.

On a disposable workspace use `node scripts/acceptance-fuel-cards.mjs` after installing dashboard test dependencies and Chromium. Read the environment requirements in that script. It creates synthetic data and explicitly records decisions. Run the database-backed FleetFuelCard tests using a separate disposable PostgreSQL test database. Treat installed results and provider verification separately.
