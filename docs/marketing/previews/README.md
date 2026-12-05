# Static site screenshots

Captured from the actual local `site/` files on 2026-12-05 using Chromium 158. These are private review assets, not a published website.

The workspace panel within the landing page is labelled **“Interface illustration · Sample data”** / **«تصوّر للواجهة · بيانات توضيحية»**. It is a designed illustration of the product flow. It does not show a connected Fleet API or live vehicle data.

| Screenshot | View |
|---|---|
| [landing-ar-dark.png](landing-ar-dark.png) | Arabic, RTL, dark, desktop |
| [landing-en-light.png](landing-en-light.png) | English, LTR, light, desktop |
| [landing-mobile-ar.png](landing-mobile-ar.png) | Arabic, RTL, light, 360px mobile page |
| [guide-mobile-en.png](guide-mobile-en.png) | English, LTR, dark, 360px setup guide |

Use application screenshots from a real isolated sample workspace in a future update when backend integration evidence is available. Keep sample data labels and exclude personal data, credentials and internal host details.

## Operational application captures

- `overview-ar-dark-synthetic.png`, `vehicle-ar-dark-synthetic.png`, `overview-ar-mobile-light-synthetic.png`: the actual Dashboard UI with intercepted synthetic API responses. The sample data is visibly labelled. These images establish visual layout, not live-server persistence.
- `admin-login-ar-dark.png`, `admin-login-ar-mobile.png`: the production Admin sign-in bundle, with no authenticated operational data.

Real HTTP, authentication and database acceptance is recorded separately in `docs/DELIVERY-STATUS.md`.
