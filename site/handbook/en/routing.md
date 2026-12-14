# Optional route estimates

Estimate driving distance and time for ordered stops in the included part of Mutrah, Oman.

## Enable the local graph

Review the dataset and attribution in the linked source guide. In `deploy/docker/.env` set `FLEET_ROUTING_TENANTS` to the approved, case-sensitive workspace identifiers separated by commas. From `deploy/docker` use both Compose files for starts and upgrades.

```sh
docker compose -f docker-compose.yml -f compose.routing.yml up -d --build
docker compose -f docker-compose.yml -f compose.routing.yml ps -a
```

## Request an estimate

In **Trips & bookings → View record**, open an approved or scheduled trip whose end time is in the future. Sign in directly with Dispatch access for both the trip and the vehicle. Choose **Enter stops**. Select a ready vehicle for an approved trip. A scheduled trip uses its assigned vehicle.

Enter 2–20 stops in order, then choose **Estimate in this order**. To try the included `mutrah-20261209` dataset in a test workspace, use these three sample stops.

| Stop | Latitude | Longitude |
| --- | --- | --- |
| 1 | 23.6134633 | 58.5587672 |
| 2 | 23.6220651 | 58.5625258 |
| 3 | 23.6215191 | 58.5738074 |

The expected distance for this sequence is 5,892.5 metres. Choose **Close and clear** when finished.

[![Optional route estimate for a synthetic trip](../../../assets/tour/route-en-light.png)](../../../assets/tour/route-en-light.png)

## Interpret the result

OSRM uses the local road graph from © OpenStreetMap contributors under ODbL. For a missing route, check that each stop lies within 100 metres of a connected road and inside the covered area (latitude 23.607–23.632, longitude 58.548–58.581). The result excludes live traffic, navigation and stop optimization. It leaves the [trip schedule](trips.md), odometer and costs unchanged.
