# Product review screenshots

## Static site

Captured from the actual local `site/` files on 2026-12-05 using Chromium 158. These are private review assets, not a published website.

The workspace panel within the landing page is labelled **“Interface illustration · Sample data”** / **«تصوّر للواجهة · بيانات توضيحية»**. It is a designed illustration of the product flow. It does not show a connected Fleet API or live vehicle data.

| Screenshot | View |
|---|---|
| [landing-ar-dark.png](landing-ar-dark.png) | Arabic, RTL, dark, desktop |
| [landing-en-light.png](landing-en-light.png) | English, LTR, light, desktop |
| [landing-mobile-ar.png](landing-mobile-ar.png) | Arabic, RTL, light, 360px mobile page |
| [guide-mobile-en.png](guide-mobile-en.png) | English, LTR, dark, 360px setup guide |

Keep sample data labels and exclude personal data, credentials and internal host details.

## Operational application captures

- `overview-ar-dark-synthetic.png`, `vehicle-ar-dark-synthetic.png`, `overview-ar-mobile-light-synthetic.png`: the actual Dashboard UI with intercepted synthetic API responses. The sample data is visibly labelled. These images establish visual layout, not live-server persistence.
- `admin-login-ar-dark.png`, `admin-login-ar-mobile.png`: the production Admin sign-in bundle, with no authenticated operational data.

## Actual Dashboard with real API and PostgreSQL

- [real-vehicle-ar-desktop.png](real-vehicle-ar-desktop.png): vehicle detail reloaded from the real database after a completed 25 km journey; notes identify the disposable synthetic records.
- [real-overview-ar-desktop.png](real-overview-ar-desktop.png): actual persisted activity in Arabic, with the profile language menu open after the verified language change.
- [real-overview-ar-mobile.png](real-overview-ar-mobile.png): the real-data overview at 360 CSS pixels; horizontal overflow check passed.

These three images came from the production Dashboard bundle connected to the Release API running locally in Development mode with disposable PostgreSQL. No API responses or authentication state were intercepted or injected. The workspace and records are synthetic, and the database was removed afterward. This is local integration evidence, not a deployed production service. The [33-check result](../../acceptance/real-dashboard.json) records the exact scope.

All application and database acceptance is consolidated in [delivery status](../../DELIVERY-STATUS.md).
