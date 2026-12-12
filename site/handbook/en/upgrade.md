# Upgrade an existing installation

Move from v1.0.0 to v1.1.0 while retaining the original database and storage settings.

## Before changing files

Prepare and test a [coordinated backup](backup.md). Record the Compose project, overrides and volume names. [Verify the new archive](releases.md) and extract it in a separate folder. Rehearse the upgrade on a restored copy first.

## Switch versions

1. Privately copy the existing `deploy/docker/.env` to the matching location. Compare it with the new `.env.example`. Preserve the credentials, keys and mounts.
2. Pause writes and stop the old deployment using its original Compose configuration. Avoid `down -v` because it deletes volumes.
3. Start the new services using the same project name and overrides. Only one installation should access the live data.
4. Verify migration and readiness. Check previous bookings, costs, permissions and files before allowing writes.

## If validation fails

Keep writes paused and review database compatibility. Reverting the application alone cannot reverse a schema migration. Use the tested recovery procedure for the matched version and data.
