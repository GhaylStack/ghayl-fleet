# Trips and booking calendar

Check a vehicle and driver, schedule the trip and record the actual return.

## Find an opening

Open **Trips & bookings → Booking calendar**. Choose up to 31 UTC dates including the last day. Dispatchers can check a vehicle or driver over a precise interval. The result shows availability within your scope. Saving checks for conflicts again.

## Follow the trip

| Stage | Dispatcher action |
| --- | --- |
| Request | Enter a title, origin, destination, start and end. The end must be in the future. When approval is enabled, wait for an authorized decision. |
| Schedule | Select a ready vehicle and a driver if required. For a borrowed vehicle, check that the [assignment](assignments.md) covers the period. |
| Depart | Start within the scheduled interval. Check for new restrictions and record the actual odometer in the displayed unit. |
| Return | Enter the final reading, at least as high as the latest vehicle reading, and complete the trip. Check the vehicle's history. |

## Record a field checkpoint

The updated Dashboard source after v1.1.0 adds checkpoint tools for signed-in Dispatch users working under their own accounts. Load Trips while connected. When parked, open **Start** or **Complete**. On return, compare the distance since departure with the expected trip.

1. If service drops, enter the odometer and choose **Save reading in tab**. Leave that tab open. A saved draft does not start or complete a trip.
2. Reopen the same trip action in the same tab. Choose **Use saved reading**, check the value and re-enter any notes. Reconnect and choose **Confirm action**. There is no automatic submission.
3. The server uses confirmation time and rechecks permissions, the trip revision and applicable rules. A late departure may be rejected. After a network error, refresh the trip to see whether it changed before trying again. Discard outdated drafts.

The browser keeps the reading and identifying metadata in session storage, scoped by workspace, account, trip and action. Drafts can be reused for up to 24 hours. Clear them on shared devices. Successful submission or signing out in this tab clears the relevant draft. The first page load requires a connection.

## Optional location check

Choose **Get location once** only when authorized. Use HTTPS or localhost and allow the browser to read the device position. Review coordinates, reported accuracy and UTC timestamp. A browser fix may be approximate. **Copy checkpoint** puts the reading on the system clipboard, where other apps may see it. Clear the clipboard separately. Fleet clears the displayed fix when you hide the page or dismiss the dialog and never sends it with the trip or saves it in the draft. Location access is optional.

## Verify the distance

For example, departure at 1,000 km and return at 1,025 km adds 25 km to completed-trip distance. The [cost report](reports.md) uses that distance. An optional [route estimate](routing.md) leaves the readings unchanged.

If scheduling fails, check overlapping bookings, expired documents, the driver's active status and open [blocking defects](inspections.md).
