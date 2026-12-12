# Fleet API and conflict handling

Use scoped reads and distinguish a stale edit from a missing permission.

## Make a scoped request

Use an authenticated bearer session and a resolved tenant. Tenant isolation also applies in personal mode. Keep tenant identity out of request bodies. Request Arabic with `Accept-Language: ar` or English with `Accept-Language: en`.

```http
GET /api/v1/fleet/vehicles?page=1&pageSize=20 HTTP/1.1
Accept-Language: en
```

Add authentication through the client. This excerpt omits credentials. Lists return `items`, `totalCount`, `page` and `pageSize`. Use `vehicleId` to filter trips and work orders.

## Handle responses

| Status | Action |
| --- | --- |
| 400 | Check the stable error code and correct the fields. |
| 403 | Verify the required [permission](permissions.md). |
| 404 | Check the record ID and visibility. |
| 409 | Refresh the revision or resolve a scheduling conflict before retrying. |

## Write consistent data

Use camelCase JSON, dates in `YYYY-MM-DD` and timestamps with a UTC offset. For `Fleet.StaleRevision`, show the intervening edit. For `Fleet.ScheduleConflict`, refresh availability. Check the linked contract for the request body of each operation.
