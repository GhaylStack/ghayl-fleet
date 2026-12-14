# How a booking is saved

Follow a request from the web interface to a committed Fleet record.

## Clients and service

Admin manages workspaces and identity. Dashboard provides vehicle operations. Both use the ASP.NET Core API. Aspire coordinates services when you run the code locally. For the packaged local installation use Docker Compose.

## Request path

1. Dashboard submits a trip change with the current revision.
2. The API resolves the tenant and checks the user's [permission and organizational scope](permissions.md).
3. The Fleet service verifies availability, readiness and the applicable time interval. A conflicting concurrent change can be rejected.
4. PostgreSQL persists the accepted record. Refresh the calendar to inspect the saved state.

## Storage boundaries

The `fleet` schema holds operational records. RustFS holds uploaded objects and Valkey supports caching and data protection. The migrator applies explicit database changes before the API becomes ready. Include all stores in the same [recovery plan](backup.md).
