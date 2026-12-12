# Troubleshoot startup and access

Identify whether a failure belongs to Docker, a service or the signed-in workspace.

## Inspect services

Run these checks from `deploy/docker`. Remove secrets and account details from any logs you share.

```sh
docker compose config --quiet
docker compose ps -a
docker compose logs --tail 80 migrator
```

| Symptom | What to check |
| --- | --- |
| Engine unavailable | Start Docker in Linux container mode. Verify `docker info` and `docker compose version`. |
| Port already in use | Update the port and matching service URL together in the private configuration. Check shell overrides. |
| Existing data but missing configuration | Restore the matching original `.env` from backup. Generating fresh credentials can leave the database inaccessible. |
| Sign-in rejected | Use the root account in Admin and the [provisioned workspace account](workspace.md) in Dashboard. Changing `SEED_ADMIN_PASSWORD` after account creation cannot reset its password. Use account recovery. |
| Missing password reset email | The default local installation delivers to Mailpit at `http://localhost:8025` on the Docker host. Check that inbox. |

## Check a missing record

Confirm the workspace ID, current filters, owning unit and [operation permission](permissions.md). An expired temporary assignment can change the visible records. Reload after a revision conflict and compare the saved values before trying again.

## Check a refused trip

Review overlapping times, technical condition, documents, driver and any open blocking work. A calendar preview can become stale before [scheduling](trips.md).
