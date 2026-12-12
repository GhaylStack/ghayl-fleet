# Ghayl Fleet engineering guide

Ghayl Fleet is a general-purpose fleet and maintenance application generated from GhaylStack v1.0.1. It serves individuals, small teams, businesses, and institutions. The owner authorized v1.0.0 for the verified web and server scope. Record unavailable device and provider checks as deferred with their prerequisites. Never count them as passed.

## Product and architecture

- Reuse GhaylStack authentication, tenant isolation, organizational scopes, permissions, UI primitives, localization, audit, files, and notifications before adding alternatives.
- Fleet rules belong in `src/Modules/Fleet`; keep module boundaries behind contracts. All tenant access is mandatory. An optional organizational unit never makes tenant isolation optional.
- Support personal, team, and organization operating profiles through configuration. Avoid institution-specific terminology or hard-coded approval chains.
- Preserve separate ownership, temporary assignment, technical condition, and schedule availability. Validate time intervals and concurrency in the server.
- All product copy and errors must work in Arabic and English, RTL and LTR, light and dark themes, and narrow screens.
- Ghayl AI is optional. Fleet's normal operations continue when AI is unconfigured or unavailable. No fabricated AI, tracking, analytics, or success states.
- Preserve existing license and third-party attribution. Any new dependency needs a clear purpose and compatible terms.

## Delivery and validation

- Keep migrations explicit and reversible where practical; never use EnsureCreated as a deployment substitute.
- Test permission and tenant boundaries, concurrent scheduling, inventory consistency, maintenance restrictions, and real persistence.
- Keep publication workflows opt-in. Do not publish a site, package, container, or GitHub release publicly while the repository is private.
- Document implemented features and remaining acceptance work honestly. Do not inherit GhaylStack's test totals as Fleet test results.
- Never commit credentials, local runtime data, logs containing access tokens, build output, or production data.

## Parallel work ownership for the initial implementation

- Backend agent: `src/Modules/Fleet/**`, `src/Tests/Fleet.Tests/**`, and `src/Host/GhaylFleet.Migrations.PostgreSQL/Fleet/**`.
- Frontend agent: `clients/dashboard/**`.
- Product/launch agent: `site/**`, `docs/marketing/**`.
- Root integrator: host registration, solution/project references, Admin, root documentation, CI, deployment, integration tests, and final review.

Coordinate contract changes before modifying another owner's files.
