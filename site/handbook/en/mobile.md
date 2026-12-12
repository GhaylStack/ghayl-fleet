# Mobile web and native source

Use Dashboard in a phone browser and review what the native client can do in development.

## Web access

Open the operator-provided Dashboard address with your workspace account. The default localhost URLs belong to the Docker host. For access from another device, use a [configured network deployment](deployment.md).

[![Arabic mobile web overview with synthetic activity](../../../assets/tour/overview.png)](../../../assets/tour/overview.png)

This earlier capture shows the web interface with test records. The stable distribution covers web and server.

## Native development

The Expo client source supports trip search by title, reference or place. Times follow the device zone. View allows inspection of trip records, Approve enables decisions and Dispatch enables scheduling and trip readings. Create new trip requests on the web. Trip actions on mobile require a connection. A driver record alone does not grant sign-in.

## Offline scope

In the updated web Dashboard, Dispatch users can [save an odometer draft in the current tab](trips.md) and confirm it online. This feature is separate from the Expo inspection queue.

Maintain users can queue inspection drafts. Recheck access and revisions at synchronization. Android emulator checks used synthetic records. Physical Android and iOS devices, native iOS execution and end-to-end offline synchronization still need validation. The source ZIP contains no signed store installers.
