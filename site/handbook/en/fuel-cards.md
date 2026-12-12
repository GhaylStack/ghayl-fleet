# Fuel and card reconciliation

Match a statement transaction to an existing fuel entry while keeping the cost counted once.

## Record the fill

With Dispatch access, record the eligible vehicle, fill time, litres, amount and odometer. Keep backdated readings in chronological order. For electric vehicles use [charging sessions](charging.md).

## Prepare the statement

In **Fuel log → Reconcile fuel cards**, sign in directly with Manage access to the vehicle owner. Retired and electric vehicles are ineligible. Upload no card numbers, PINs or personal information. Choose a local UTF-8 CSV of up to 500 rows and 1 MiB. Map exactly eight columns. Only the odometer value may be blank.

```csv
provider,transactionId,vehicleCode,occurredAt,amount,currency,litres,odometerKm
demo,TX-EXAMPLE,CAR-01,2026-10-02T09:30:00+04:00,3.125,OMR,12,1010
```

This synthetic example assumes an OMR workspace. Use a unique transaction reference, an explicit time offset and at most three decimal places.

## Reconcile and check

Preview locally, validate, then confirm import. Choose the vehicle and review pending evidence. Match only one eligible fill. Leave ambiguous items pending or reject them. Reviewed items retain history when you unlink a match or reopen a rejection. Verify the [cost total](reports.md) stayed unchanged. This workflow needs no provider login.
