# Electric and hybrid charging

Record energy in kWh and the actual session cost separately from liquid fuel.

## Add a session

With Manage access choose an electric or hybrid vehicle. The form generates the transaction ID. Enter start and end times with UTC offsets, such as `2026-10-02 09:00+04:00`. The end must follow the start and cannot be in the future. Enter the energy delivered and the cost in the workspace currency. Use zero for a free session.

## Import sessions

Choose **Import charging sessions**, select one vehicle and download its template. The file and request are limited to 128 KiB, with up to 100 rows. Use a distinct UUID for each transaction. Location may be blank.

```csv
transactionId,start,end,energyKwh,totalCost,location
51c72190-6173-4894-a399-010ffe3a2557,2026-10-02T09:00:00+04:00,2026-10-02T10:00:00+04:00,12.5,0,Demo
```

Validate the batch, compare existing and new counts, then confirm. Keep the same IDs when retrying the unchanged file.

## Review a correction

Open the session history and give the reason for the correction. Check the new revision and the charging column in [reports](reports.md). The reporting date follows the end of the session. Direct charger feeds are outside this release.
