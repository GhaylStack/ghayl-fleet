# Roles and organizational scope

Choose the least access needed for each operation and check the owning unit.

## Fleet grants

Use the prefix `Permissions.Fleet.` for these grants. Combine View with the operations a person needs.

| Grant | Typical task |
| --- | --- |
| `View` | Read authorized vehicles, trips and reports |
| `Manage` | Manage vehicles, drivers, assignments, charging, expenses and card reconciliation |
| `Dispatch` | Schedule trips, record readings and liquid fuel |
| `Maintain` | Record inspections, repairs, stock, purchases and warranties |
| `Approve` | Decide on trip requests or approve purchase orders |
| `Settings` | Configure workspace policies and display units |

## Verify scope

Sign in with a test account in the intended workspace. Check one allowed record and one outside the granted unit. A workspace-level record still belongs to its tenant. An active assignment can permit operations without transferring financial authority. [Report downloads](reports.md) also require Reporting View and Export.

## Diagnose a denial

Review the current workspace, action-specific grant and unit. Check the [API response](api.md) before changing any role. A missing record can reflect scope or a filter.
