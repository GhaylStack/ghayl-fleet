# Maintenance outlook and optional AI

Review the recorded usage behind an estimated odometer date.

## Check the source readings

Open the outlook for a [recurring rule](maintenance.md). Review completed trips, odometer readings and service history. Fleet estimates when the vehicle may reach a distance threshold using observed travel per elapsed day over a window of up to 90 days. If history is insufficient, review the reason before relying on the estimate.

## Compare with the schedule

The recorded date, distance and engine-hour bounds determine when a work order is due. A projected date cannot reschedule the rule or predict a mechanical failure.

In the updated source after v1.1.0, each active threshold shows how many calendar days, miles or kilometres, or engine hours remain. A reached or exceeded limit is highlighted even when there is too little trip history to estimate a date. Days use the workspace time zone at the time of the server reading. Refresh the outlook after updating a reading or crossing midnight. If a limit is reached, check for an active work order before scheduling service.

## Optional local bridge

An approved Ghayl AI adapter can select up to three observations from a maximum of twenty authorized records. Fleet rechecks the revisions and shows the original values. The manual view remains available if the adapter is missing or returns an invalid response. Review retention and test compatibility before enabling the bridge. The release includes no bundled model.
