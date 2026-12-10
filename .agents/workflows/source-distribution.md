# Private source ZIP verification

Read the canonical [engineering guide](../../AGENTS.md), the [source ZIP instructions](../../START-HERE.md#source-zip) and the [release checklist](../../docs/marketing/release-checklist.md). Use the candidate assigned by the integrator.

1. Verify a clean checkout. Capture the full commit and build a private `git archive` ZIP in a separate evidence folder. Record whether the bytes came from local Git or the existing [downloaded-installation workflow](../../.github/workflows/install-acceptance.yml). The same source can have different ZIP checksums.
2. Check the ZIP against the tracked tree. Verify a single top-level folder, safe unique paths, no symlinks, matching source bytes with committed line-ending rules applied, required launchers/build inputs and the complete [notices](../../THIRD-PARTY-NOTICES.md). Review credential-like values and exclude private configuration, build outputs and local test/run data. Tracked test code and sanitized historical receipts are part of the source.
3. Extract the archive into a fresh path with spaces and verify the first-run inputs there. Record the filename, SHA-256, source manifest and results outside the repository. Keep the dry run distinct from an actual startup, operation and recovery check. The existing [operations guide](../../docs/OPERATIONS.md) defines the installed-system procedure.
4. Match the exact archive and candidate before updating release claims. Record validation limits and independent review. Keep the archive private during acceptance under the canonical publication rules.
