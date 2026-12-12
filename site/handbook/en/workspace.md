# Create your first workspace

Separate platform administration from daily vehicle operations.

## Sign in to Admin

1. Open `http://localhost:8081`. Use tenant `root` and `admin@root.com`.
2. Read `SEED_ADMIN_PASSWORD` in `deploy/docker/.env` locally. Change the password after signing in and keep the file private.
3. In tenant management, choose a workspace ID such as `my-fleet` and create a separate administrator account. Wait for provisioning to finish.

## Configure Dashboard

Open `http://localhost:8082` with that workspace ID and its administrator. The root account belongs in Admin. A new workspace starts empty.

| Profile | Suggested first settings |
| --- | --- |
| Personal | Add your vehicle and decide whether you need a driver on each trip. |
| Team | Assign dispatch rights and choose whether trips need approval. |
| Organization | Define owning units and grant access to the teams responsible for them. |

In guided setup, verify the time zone, units and currency before recording costs. Financial records lock the currency. Server settings persist across devices. Setup progress stays in this browser for the current account and workspace.

## Check the result

[Create one vehicle](vehicles.md), reload its record, then try a [booking](trips.md) before importing more records. Review [permissions](permissions.md) if a user cannot see it.
