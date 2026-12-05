# Security

During private development, report a vulnerability through a private repository issue or the owner's existing private project channel. Include the affected commit, reproducible steps with synthetic data, and the expected permission boundary. Do not include tokens, credentials, personal data or production dumps.

Fleet reuses GhaylStack identity and tenant resolution, and applies resource permissions, organizational scope, revision checks and transactional business rules. Personal mode changes workflow defaults; it never disables authentication or tenant isolation.

Production needs independent signing keys, database credentials, administrator credentials, mail delivery, allowed origins and storage. Rotate initial administrator credentials after provisioning. Use least-privilege runtime database access and elevated access only for the deployment migrator.

Keep the repository private during acceptance. CI does not publish containers, packages, Pages or releases. Store deployment credentials in the target secret manager. See [operations](docs/OPERATIONS.md) and [delivery status](docs/DELIVERY-STATUS.md).
