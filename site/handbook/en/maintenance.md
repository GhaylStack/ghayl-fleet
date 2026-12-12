# Recurring service and templates

Set date, odometer or engine-hour intervals and check when the next order will open.

## Set the rule

Choose the vehicle and one or more intervals. Set the first due value or let Fleet add the interval to the current date or reading. Reaching any enabled bound makes the rule due. For shared schedules, copy a published service template or follow its version. Review changes before advancing a followed version.

## Run and verify

The job checks active, unexpired workspaces every five minutes while job services are running. A user with Maintain access can also run due rules. Check the generated order before retrying. A due rule has one active occurrence.

For a 5,000 km interval completed at 20,150 km, the next distance threshold is 25,150 km. Enter actual completion readings including engine hours when required.

## Pause or cancel

Pausing stops future generation and keeps active orders. Cancelling only an order leaves its rule enabled and can produce a replacement on the next due run. Use the [outlook](outlook.md) to review usage behind a projected date.
