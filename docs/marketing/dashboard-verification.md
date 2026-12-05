# Dashboard verification — 2026-12-05

## Final source state

- `npm ci --no-audit --no-fund`: successful; no new production dependencies.
- `npm run build`: exit 0, TypeScript and Vite production build successful.
- `npm run lint`: exit 0, 0 errors and 12 inherited Fast Refresh warnings. No warnings originate in the Fleet module.
- `git diff --check -- clients/dashboard`: successful.
- Production `demoMode` is false; browser fixtures live under tests only.

## Browser evidence

| Invocation | Result | Follow-up |
| --- | --- | --- |
| Full dashboard, 403 tests, 3 workers | 398 passed, 5 failed | All five examined and resolved or rerun on frozen source |
| Affected tests and final visual review, 13 tests, 1 worker | 12 passed, 1 failed | Paused test clock needed to resume after the observed sign-out so the lazy login page could load |
| Final inactivity regression, 3 tests, 1 worker | 3 passed | Warning, keep-session, and automatic sign-out with notice all verified |

The five full-run failures were: a 3-second inactivity warning window raced page loading; a Portuguese first-paint test expected the old starter footer; a login beforeEach exceeded its limit during resource pressure; and two localization tests encountered a Vite HMR context boundary while source files were changing. The inactivity test now controls time with Playwright Clock and retains all behavioral assertions. The Portuguese first-paint observer checks the current Fleet footer. The other three cases passed on frozen source without changing production authentication or weakening deadlines.

All 20 Fleet tests passed in the full invocation. The final visual tests additionally assert the shared OMR formatter (OMR 215.350 and OMR 480.000). All four data-boundary tests passed after final catalog updates. Evidence covers the 403 unique dashboard checks across the full and targeted invocations; the recorded full invocation itself retains its initial 398/403 result.

Tests intercept API responses to exercise the actual React interface and authenticated request contracts. Backend persistence and authorization acceptance are validated separately by the backend/integration workstream. Standard CI uses the committed Playwright configuration. Local execution used a temporary runner with an available Chromium executable; no local executable path was committed.

## Screenshots

The three final Dashboard PNGs in [previews](previews/README.md) render the production React components with labelled synthetic fixtures. The desktop overview shows OMR, services due, and the RTL-safe readiness count. The vehicle record shows the correct distance-unit label, ungrouped model year, and a demonstration-data note. The 360px phone capture passed the no-horizontal-overflow assertion.

No commit, push, repository visibility change or deployment was performed by the dashboard workstream.
