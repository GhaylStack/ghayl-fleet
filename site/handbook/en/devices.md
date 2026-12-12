# Location and diagnostics

Review recent Traccar positions and read-only OBD-II captures on authorized vehicles.

## Prepare the integration

Keep device access disabled until the operator approves each vehicle, device mapping, consent period and retention policy. Set up a restricted read-only provider account. Use the deployment files described in the source guide. Keep credentials outside the repository.

## Review a reading

Sign in directly with workspace-wide Settings and Manage access to the current vehicle owner. Open the vehicle device panel and confirm the approved connection. For diagnostics, copy the mapping ID and revision to the trusted capture gateway before refreshing. Check the origin and time of a position before using it. Traccar supplies recent positions on request. OBD-II imports normalized captures from a separate adapter. Fleet does not pair directly with a Bluetooth reader or send commands to the vehicle.

## Understand coverage

Speed observations depend on authorized driver mapping, timestamps and sample coverage. They cannot establish a driver's safety. Disconnect when authorization ends. The release used synthetic sources for these checks. Physical devices and field accuracy require separate verification.
