# Import vehicles from CSV

Map your columns and correct row errors before saving the batch.

## Prepare a small file

Use UTF-8, at most 500 rows and 1 MiB. Include code, registration, make, model and year. Supply kilometres and engine hours in their stored units, even if the display uses miles. Use `YYYY-MM-DD` for dates. Try this synthetic row in a disposable workspace.

```csv
code,registration,make,model,year,kind,fuelType,odometerKm
CAR-01,TEST-01,Example,City,2024,car,hybrid,1000
```

## Preview and commit

1. Choose the file and map each column to its field. Saved mappings store headers and assignments locally for this account and workspace.
2. Choose an owning unit for the batch if needed. Leaving it empty creates workspace-level records.
3. Preview the rows, correct duplicate codes or registrations in the file, then validate again. Preview does not save vehicles.
4. Confirm the import. The server validates the whole batch before committing it. Search by code and verify the owner and odometer.

## Choose the correct importer

A card statement uses the [fuel-card format](fuel-cards.md). A charger log uses the [session format](charging.md). Each has a different set of columns.
