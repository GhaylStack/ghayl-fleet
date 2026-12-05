# Release readiness / جاهزية الإطلاق

**Current publication state: private preparation.** Checkboxes below are acceptance gates to be filled from evidence. They are not a record that tests have passed. The project owner controls the final visibility and publication step.

**الحالة الحالية:** تجهيز خاص. تُحدَّث البنود بنتائج فعلية مرتبطة بالإصدار؛ وجود هذه القائمة لا يعني اجتيازها.

## Product and claim review

- [ ] Record the exact release commit/tag and reconcile it with [feature status](feature-status.md).
- [ ] Confirm all named landing-page workflows against the real server.
- [ ] Confirm the product serves personal, team and organization modes without a mandatory TMS-only process.
- [ ] Keep AI, live telematics, native mobile and other pending integrations labelled with their real status.
- [ ] Replace sample illustrations only with authentic sample-workspace screenshots, with no customer data, personal information or secrets visible.
- [ ] Remove invented or unsupported performance, adoption, certification and savings claims if any appear in subsequent edits.

## Application acceptance evidence

- [ ] Build the solution and both web clients using the declared toolchain; retain relevant results.
- [ ] Test authentication, permissions, tenant isolation and organizational scope through the server.
- [ ] Exercise task create → optional approval → schedule → start → complete, plus cancellation and invalid transitions.
- [ ] Exercise conflict detection for vehicles/drivers, expiry/eligibility restrictions and concurrent revisions.
- [ ] Exercise failed inspection → linked work order → parts/cost → completion and review of vehicle readiness.
- [ ] Verify service plans at date, odometer and engine-hour thresholds, including overdue cases.
- [ ] Verify fuel entries, stock balances, reports and CSV export against source records and selected periods.
- [ ] Validate CSV review, row errors, duplicates and final import against a real database.
- [ ] Confirm fresh workspaces remain empty until users add data.

## Web and site acceptance

- [ ] Check Arabic RTL and English LTR on small phone, tablet and desktop widths.
- [ ] Check dark and light themes, long text, loading/empty/error states and keyboard focus.
- [ ] Check tab controls, navigation, language persistence, real guide links and local assets.
- [ ] Check reduced motion, browser zoom, readable contrast and screen-reader labels.
- [ ] Check that product pages do not call analytics, online fonts, AI providers or undisclosed third parties.
- [ ] Record known browser/device limitations explicitly; do not describe partial coverage as complete certification.

## Operational preparation

- [ ] Verify production configuration, secret delivery, TLS, allowed origins and authentication settings.
- [ ] Remove or disable development credentials/data before public operational use.
- [ ] Verify database migrations, backup restoration and retention expectations in the actual target environment.
- [ ] Confirm operator documentation for deployment, recovery, monitoring and upgrades.
- [ ] Review licenses, attribution and actual service/legal/contact details for the chosen distribution model.

## Final visibility step

- [ ] Verify the repository remains **private** while preparation is private.
- [ ] Verify any preview deployment also has access control; `noindex` alone is not a privacy boundary.
- [ ] Record the approved real public destination before adding canonical/OG URLs, download links or invitations.
- [ ] Reconcile setup commands with current `global.json`, client engines, AppHost and release documentation.
- [ ] Update website status and indexing only when the actual release is approved for publication.
- [ ] Publish only the reviewed release and approved material; do not automatically post to social/email channels.

## Evidence record template

| Field | Value to record |
|---|---|
| Commit/tag | Exact identifier |
| Environment | OS, SDK, Node, database and browser/device used |
| Checks | Commands and meaningful workflows exercised |
| Results | Passed, failed, blocked and known limitations |
| Artifacts | Build logs, screenshots or reports without secrets |
| Visibility | Repository and preview access state |
| Release decision | Owner decision and date |

The release evidence belongs alongside technical release documentation. Marketing copy should summarize the outcome truthfully and point readers to the relevant guide.
