# Validation and release scope

Choose checks that distinguish a browser preview from a saved server operation.

## Run local checks

After [developer setup](development.md), run these commands from the repository root.

```sh
npm run lint --prefix clients/dashboard
npm run build --prefix clients/dashboard
dotnet test src/Tests/Fleet.Tests -c Release
```

Persistence tests need a disposable PostgreSQL connection through `FLEET_TEST_CONNECTION`. Review skipped tests. Browser suites may intercept HTTP. Verify the saved state separately with the real API and database.

## Exercise one journey

In an isolated workspace, use a synthetic vehicle to book and complete a trip. Reload the odometer, check the cost denominator and try an overlapping reservation. Repeat with Arabic and English and a restricted account.

## Read release evidence

The release covers the web app and server. Recorded local installation checks used Linux x86-64 containers on Ubuntu under WSL2. Review the acceptance record for exact conditions. [Native devices](mobile.md) and [external feeds](devices.md) need independent field checks.
