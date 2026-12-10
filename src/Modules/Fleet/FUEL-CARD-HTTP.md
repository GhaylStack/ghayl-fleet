# Fuel-card candidate and activation checks

The candidate is intentionally absent from ordinary Fleet composition. Keep it unregistered until 01B privacy review, authorized installation tests and the policy decisions below are complete. This document is a test plan. A passing composition test alone provides no evidence about proxies, middleware ordering, deployed permissions or database behavior.

## Candidate contract

All operations use POST under the reserved versioned Fleet prefix `/fuel-cards`. Send UTF-8 application/json, no content encoding and no query string. Never upload a file, payment credential, card number or free-text note. The client must show a localized preview and require explicit confirmation for each write. Never promote validation to import or a suggested candidate to a decision automatically.

| Suffix | Input | Success |
| --- | --- | --- |
| /validate | Canonical evidence array, at most 500 rows and 1 MiB | Validated count only |
| /import | Same array, independently validated at write time | Imported count only |
| /pending | `vehicleId`, `limit` (1–50), and `after` (explicit null or the returned cursor), at most 4 KiB | Pending evidence for the selected current owner, excluding provider and transaction references |
| /reviewed | Same bounded vehicle request and cursor as /pending | Approved display fields plus state and sequence of the latest accessible decision |
| /review | Object containing the surrogate evidenceId | Evidence and vehicle revisions, current decision if any, candidate status and at most two scoped entry references |
| /decisions | Explicit camel-case review command, at most 4 KiB | Decision ID, sequence, state and any linked fuel entry ID and revision |

Both review requests have a 4 KiB limit. The command requires evidenceId, evidenceRevision, vehicleRevision, expectedSequence, previousDecisionId (explicit null for the first decision), requestId, action and reason. Supply fuelEntryId and fuelRevision together when linking. Use a distinct request UUID for each action and reuse it only for an identical retry. The service enforces the allowed transitions. An unmatch or correction appends a compensating decision. No operation creates an expense or a fuel entry. The original entry remains the sole cost source.

Every route requires authentication and Fleet Manage. Even if an ordinary policy cache admits the caller, the candidate filter verifies active Manage before parsing any body. The internal import adapter independently verifies active Manage before reading the body. Import checks current grants again under the tenant lock and checks each distinct owner. Review verifies active Manage, current owner and eligibility before returning evidence or replaying a receipt. Shared null-unit vehicles require active workspace-wide organization authority. Other owners require a live unit grant or current workspace authority over an active unit. Temporary beneficiary access confers no review rights. Review requires evidence and current vehicle to have the same unit. Retired and electric vehicles are ineligible.

Before activation verify revocation in the installed system, including a fresh permission check before parsing discovery, review and decision bodies. Settle transfers away and back and cross-unit duplicate-reference disclosure. The cursor is a position in the selected vehicle's live queue. Each page rechecks the current owner and vehicle revision.

## Revisiting a decision and downloading counts

The isolated Arabic and English candidate can reopen a reviewed record through /review. The reviewed list checks active ownership before and after paging. It includes only the latest decision for each eligible record. A linked entry must still match the vehicle, owner and recorded revision. Reopened records can also appear in the pending list. Neither list is an immutable historical snapshot.

An explicit download repeats /reviewed for the same vehicle and cursor. A denied, unverifiable or changed page produces no file. The CSV gives only the number of matched, rejected and unmatched decisions on that one live page. It contains no transaction rows, identifiers, actors, references, timestamps, amounts or running totals. Each page is independent. Protect local copies and establish permission, retention and deletion rules before enabling downloads.

Any row-level export needs an approved field list, recipients, purpose, retention period, deletion process and provider rights. This candidate implements only aggregate page counts. Production registration remains disabled.

## Required verification before enabling

1. Review provider reference rights, retention, correction, export and deletion policy. Keep the strict field allowlist and conservative numeric identifier rejection. They cannot prove an arbitrary reference contains no payment data. Verify approved reference formats and reject unsafe inputs before ingestion. Approve Arabic and English confirmation, conflict and unavailable states.
2. On a disposable migrated PostgreSQL installation, run `dotnet test src/Tests/Fleet.Tests/Fleet.Tests.csproj -c Release --filter FullyQualifiedName~FleetFuelCard` with FLEET_TEST_CONNECTION configured. Require executed persistence cases, reviewed migration and rollback, immutable history, tenant constraints, atomic duplicates and concurrent retries. Run the framework and auditing sensitive HTTP suites on the same candidate. Confirm ordinary application routes still omit this group.
3. In a separately authorized test-only composition behind the intended proxy, exercise the candidate with legitimate provisioned identities and synthetic data. Never bypass authentication, seed privileged tokens into logs or use real payment data. Verify anonymous rejection, authenticated View/Dispatch/Maintain-only rejection, wrong tenant, inactive or unrelated unit, temporary beneficiary, shared scope, transfer, retirement and revoked permission between preview and write. Verify that a current owner with Manage can validate without mutation, explicitly import, preview, match, reject, unmatch, correct and replay. Check stale revisions, ambiguous choices, duplicate references across units and concurrent updates without leaking another owner's existence. Compare costs, odometer and fuel entries before and after.
4. Apply no-store and sensitive handling at ingress, before routing and authorization, and through exception re-execution. The endpoint filter only runs after dispatch. Disable request and response body capture, query logging, buffering to disk, transparent decoding and sensitive SQL parameters throughout the path. Exercise success, malformed input, unknown and duplicate fields, invalid UTF-8, chunked overflow, encoded input, cancellation, client disconnect, wrong method or version, unsupported media, authorization failures, throttling, database failure and exception handling in every supported deployment configuration. Confirm no-store on every response, including early 4xx and 5xx responses.
5. Use distinct harmless synthetic markers for valid evidence and rejected fields, headers, query, correlation values and exception chains. Search proxy, server, framework, EF, trace, monitoring, queue, audit, temporary storage, response and browser sinks, including downstream exports. Only approved evidence columns may retain intended imported fields. Require zero unexpected markers, metadata-only HTTP audit, value-free scoped activity and generic localized failures. Record tested revision, configuration, role matrix, status, sink inventory, sanitized counts and gaps separately. Missing access to a sink leaves verification open.

No provider feed, host registration, entitlement change or installed acceptance is included here.
