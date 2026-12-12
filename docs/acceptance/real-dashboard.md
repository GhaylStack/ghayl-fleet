# Real Dashboard acceptance — 2026-12-05

**Result: passed, 33 checks, exit 0.** The production Dashboard build was served locally and connected to the actual Release API with a newly migrated disposable PostgreSQL database. The API used local Development runtime configuration with demo seeding disabled, generated credentials and an explicit frontend CORS allowlist. Every Fleet write was submitted through the real browser UI. No API response interception, mocked data response, injected JWT or pre-authenticated browser storage was used.

The browser observed 185 API responses. The only non-success response was the intentional HTTP 403 when a platform root administrator attempted Dashboard login. Seven Fleet writes succeeded, alongside the real profile language update. No uncaught browser errors were observed. The database, API and browser were stopped after the successful run.

## Exact first-workspace sequence verified

1. Apply the real database migrations and seed the root administrator with a generated password supplied through process environment variables.
2. Authenticate the root administrator against the platform administrative API with `tenant: root` and `X-Ghayl-App: admin`.
3. Create a tenant through `POST /api/v1/tenants`. This acceptance used the synthetic identifier `real-ui-acceptance` and an explicit tenant administrator email/password. The API returned 201.
4. Poll `GET /api/v1/tenants/real-ui-acceptance/provisioning` until the real migration/seed worker reports `completed`.
5. Verify that entering root SuperAdmin credentials into the Dashboard is rejected with 403 and the visible instruction to use the Admin application.
6. On the Dashboard login form, enter the **tenant identifier** `real-ui-acceptance`, the tenant administrator email `ui-admin@example.test`, and its generated password. The deployment runtime default was still `root`; the tenant field was explicitly changed for this login.
7. The actual issued JWT had the selected tenant claim, and the selected tenant context survived a browser reload. The runtime login default did not replace the authenticated workspace.
8. Configure the workspace from the Dashboard. This run saved a personal operating profile, OMR, Asia/Muscat, and optional driver/approval requirements, then verified the saved workspace name after reload.

The administrative provisioning step above was driven through the real platform API. The Dashboard sign-in and all Fleet business operations were driven through the actual built user interface. The documented product onboarding should direct the platform operator to Admin, then direct the newly provisioned tenant administrator to Dashboard with the tenant identifier.

## Actual persisted workflow

| Step | Verified result |
| --- | --- |
| Vehicle creation | UI-REAL-001 / TEST-UI-001 was saved with an initial meter of 1,000 km and a clear synthetic-data note |
| Vehicle reload | A fresh page load fetched the same persisted code, meter and notes from the API |
| Trip request | Created in the tenant workspace |
| Scheduling | Selected the real vehicle from the Dispatch-scoped lookup and persisted the relationship |
| Trip start | Recorded 1,000 km |
| Trip completion | Recorded 1,025 km and completed status |
| Vehicle fuel quick action | Persisted 10.5 L and OMR 2.100; history reloaded the same entry |
| Overview | Returned one vehicle, no active trip, and the actual fuel expense |
| Report | Reconciled one completed trip, 25 km, and OMR 2.100 |
| Arabic preference | Saved through the actual self-profile API and rendered RTL |
| Phone | Arabic interface at 360px passed the no-horizontal-overflow check |

## Evidence and limits

- [Sanitized 33-check result](real-dashboard.json): check names, onboarding, successful write metadata, response counts and the expected root-login denial. Credentials, tokens and response bodies are excluded.
- [Vehicle record in Arabic](../marketing/previews/real-vehicle-ar-desktop.png).
- [Overview in Arabic](../marketing/previews/real-overview-ar-desktop.png), with the language menu open.
- [Arabic phone viewport](../marketing/previews/real-overview-ar-mobile.png).

The checked Dashboard/API source is the code candidate `3a4482e11572ce4c401b74fa5fea72087e4a22ad`. The subsequent Admin Portuguese catalog correction does not change these components.

All records and accounts are synthetic. This validates one locally integrated product journey, with Release API binaries running under Development configuration. It does not establish target-container deployment, external mail delivery, production storage, a customer fleet, live GPS or an AI integration. No production source changes were required by this acceptance journey.
