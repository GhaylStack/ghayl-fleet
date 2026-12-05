# Ghayl Fleet — English launch kit

**Use:** private release preparation. Public release copy is staged below and must be reconciled with the tested version before publishing. No publication, invitation, email or social post is sent by this document.

## Draft checkpoint — 2026-12-05

The expanded server passed **75 tests in real PostgreSQL with no failures or skips**, including 15 automation and 13 finance cases, plus a **27-check real HTTP regression** using the Development API configuration. The updated landing/setup pages passed **8 local layout cases** across Arabic/English and 360/1440px. [Backend evidence](../acceptance/competitive-backend.json) · [Site evidence](../acceptance/competitive-site.json).

The combined new interface and full source-archive Production installation/restore remain under acceptance. The **2,511 backend / 264 Admin / 403 Dashboard** results describe the earlier core baseline; they are not fresh evidence for these additions. Keep this package private and consult [Delivery status](../DELIVERY-STATUS.md) before approving any announcement.

## Positioning

- **Name:** Ghayl Fleet
- **Tagline:** Every vehicle. Every task. One clear view.
- **Category:** Vehicle operations and maintenance workspace.
- **Foundation:** GhaylStack.

**Audience:** Individual owners, small teams, service businesses, operations teams and larger organizations.

Ghayl Fleet brings vehicle records, drivers, tasks, maintenance, inspections, fuel, parts, expenses and warranties into a connected workspace. Its working modes and approval settings accommodate different team sizes. It is intended to be useful to a small owner without requiring that owner to adopt a large transport department's process.

## Short description

Ghayl Fleet organizes the use and care of vehicles in one Arabic and English workspace, with configurable workflows built on GhaylStack.

## Private-preview draft — current scope

> We are developing Ghayl Fleet for the people who use, manage and maintain vehicles. The current package extends vehicle operations with recurring work orders, expenses, warranty records and recorded-cost summaries in an Arabic and English experience. The expanded server has passed its tests; the complete interface, installation and recovery journeys are under acceptance. The repository remains private during this stage. Ghayl AI and telematics are optional integrations that are not currently connected.

## Release announcement — staged, not approved for publication

> Introducing Ghayl Fleet: a vehicle operations and maintenance workspace built on GhaylStack. Organize vehicle and driver records, plan tasks, and follow inspections and recurring work orders. Record fuel, parts and expenses, then review warranty bounds and entered costs in Arabic or English. Choose working rules that fit an individual owner, a team or an organization. Read the release's setup guide and availability notes before deploying it in your environment.

Before using this paragraph, confirm every named capability in the release evidence and replace the status on the product site. Add only the real approved repository/deployment link. Do not invent a public demo, package, hosted service, price or sign-up flow.

## Message hierarchy

1. **Vehicle-centered work:** records, assignments, care and history stay related.
2. **A workable next step:** see what needs action and open the relevant record.
3. **A fit for different organizations:** personal, team and organization modes with explicit approval rules.
4. **Arabic and English:** direction, labels and locally bundled type fit the selected language.
5. **A foundation to extend:** GhaylStack application services support Fleet's domain; optional integrations have their own status and dependencies.

## Audience examples

| Audience | Opening need | Useful first path |
|---|---|---|
| Individual owner | Keep vehicle dates and spending organized | Vehicle → expenses/warranty → service due date |
| Small service team | Know which vehicle and person are available | Vehicle/driver → task → assignment → completion |
| Workshop or maintenance team | Follow a fault through repair | Inspection → work order → parts/cost → review |
| Multi-unit organization | Manage responsibility and access | Organizational scope → roles → approval settings → assignments |

These are suggested workflows, not claims that every industry requirement or jurisdictional compliance standard is covered.

## Feature language

Use concrete verbs: record, plan, assign, inspect, review, import, export. Describe reports as **recorded costs and operational activity**. Describe technical status separately from booking availability. State that AI, GPS/diagnostics, maps and native mobile depend on their own integration or release status.

Recurring rules create work orders when recorded date/km/hour bounds are reached and advance the next cycle from actual completion. Scheduled processing depends on the job service; it does not perform a repair. Cost summaries add fuel, completed work-order actual totals and additional expenses without counting parts again; cost/km is unavailable without recorded distance. Warranty states describe entered bounds, not provider approval of a claim.

Keep guided setup and CSV column mapping marked as under acceptance until their current interface evidence is recorded. Saved mappings/checkpoints are local to this browser's tenant and user; mappings contain column names and assignments, not file rows, and do not synchronize across devices. Operational settings themselves are saved through the server.

Avoid “all-in-one replacement,” “works for every fleet,” “fully autonomous,” “predicts every failure,” “zero downtime,” “guaranteed savings,” “complete TCO,” or claims of regulatory certification. Do not publish customer counts, logos, testimonials or ROI statistics without evidence and permission.

## Brand and assets

| Token | Value | Use |
|---|---|---|
| Turquoise | `#12B8C4` | Primary brand accent |
| Cyan | `#45DDE4` | Highlight and action surfaces |
| Blue | `#146B9D` | Supporting brand tone |
| Navy | `#071827` | Dark canvas |
| Silver | `#DCE8EE` | Borders and light surfaces |
| Typeface | Tajawal, locally bundled | Arabic and Latin text; SIL OFL included |

Use the repository's Ghayl mark. The Fleet wordmark is text, so language and scale remain clear. Use the actual-application captures listed in [preview evidence](previews/README.md) within their stated version and scope; older captures do not establish the new interface. Keep the synthetic illustration explicitly labelled. Device mockups and decorative maps must not imply connected hardware.

## Delivery destinations

- Product page: `site/index.html`
- Setup and availability guide: `site/docs.html`
- Detailed release scope: [feature-status.md](feature-status.md)
- Evidence-based review: [release-checklist.md](release-checklist.md)
- Research rationale: [competitor-practices.md](competitor-practices.md)
- Arabic copy: [launch-kit.ar.md](launch-kit.ar.md)

Public URLs, pricing, support contact, availability date, legal entity and service terms are intentionally unspecified until those details exist. The product site currently leads to its actual local setup guide rather than a simulated commercial action.
