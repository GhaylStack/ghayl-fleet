# Deploy on a network

Prepare origins, storage and mail before allowing users to connect.

## Separate local and network settings

The Windows launcher targets localhost. For network use, configure exact API, Admin, Dashboard and storage origins. Terminate TLS, limit network access and provide independent credentials through your deployment environment. Keep the private configuration outside version control.

Local Mailpit collects messages on the Docker host. Configure an authorized SMTP sender for delivery. Keep operational documents in private storage.

## Check the rollout

From `deploy/docker`, use the Compose files and project name for your installation.

```sh
docker compose config --quiet
docker compose ps -a
docker compose logs --tail 100 migrator
```

Wait for the migrator to finish. Check `/health/live` and `/health/ready`, then verify sign-in, a denied action, a booking, a report export and private file access with a test user.

## Monitor the service

Track failed jobs, readiness, mail and storage errors alongside user reports. Protect diagnostic logs. Practice a [restore](backup.md) before admitting live records.
