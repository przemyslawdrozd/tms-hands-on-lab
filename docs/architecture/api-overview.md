# API Overview — Phase 1 Shared Core

> Derived from `src/Tms.Api/Controllers`, `src/Tms.Core/Services` and `src/Tms.Api/Middleware/TmsExceptionHandler.cs`.
> Business rules are described in [business-rules.md](../domain/business-rules.md).

| Item | Value |
|---|---|
| Base URL | `http://localhost:5080`. Through the Angular dev proxy, the same paths are also reachable on `http://localhost:4200`. |
| OpenAPI document | `GET http://localhost:5080/openapi/v1.json` (title "TMS AI Engineering Lab API", v1). **Development environment only.** There is no Swagger UI. |
| Health | `GET http://localhost:5080/health` |
| Sample requests | [`src/Tms.Api/Tms.Api.http`](../../src/Tms.Api/Tms.Api.http). Open it in VS Code (REST Client) or Visual Studio / Rider and run it against a freshly seeded DB. |
| Authentication | **None.** This is a training system on localhost only. |
| Format | JSON with camelCase properties. Enums are strings (e.g. `"Approved"`). Dates use ISO-8601 UTC (e.g. `"2026-12-10T08:00:00Z"`). Decimals are JSON numbers. |
| Errors | `application/problem+json` (RFC 9457). See [§ 7](#7-errors--problem-details). |

## 1. Endpoint summary (24 endpoints + health)

| Method | Path | Body | Success | Errors |
|---|---|---|---|---|
| GET | `/api/transport-orders?status=` | – | 200 `TransportOrderDto[]` | 400 (invalid enum) |
| GET | `/api/transport-orders/{id}` | – | 200 `TransportOrderDto` | 404 |
| POST | `/api/transport-orders` | `SaveTransportOrderRequest` | 201 + `Location` | 400 (BR-008, BR-009) |
| PUT | `/api/transport-orders/{id}` | `SaveTransportOrderRequest` | 200 | 400, 404, 409 LIFECYCLE |
| POST | `/api/transport-orders/{id}/approve` | – | 200 | 404, 409 LIFECYCLE |
| POST | `/api/transport-orders/{id}/assign-vehicle` | `{ "vehicleId": int }` | 200 | 400, 404, 409 BR-001/BR-010/BR-002/BR-003 |
| POST | `/api/transport-orders/{id}/cancel` | optional `{ "reason": string? }` | 200 | 400, 404, 409 BR-005 |
| POST | `/api/transport-orders/{id}/start-shipment` | – | 201 `ShipmentDto` + `Location` | 404, 409 BR-004/BR-010/BR-003 |
| POST | `/api/transport-orders/{id}/settlement` | optional `CreateSettlementRequest` | 201 `SettlementDto` + `Location` | 400 BR-009, 404, 409 BR-007/BR-006 |
| GET | `/api/vehicles?status=` | – | 200 `VehicleDto[]` | 400 (invalid enum) |
| GET | `/api/vehicles/{id}` | – | 200 `VehicleDto` | 404 |
| GET | `/api/vehicles/available?transportOrderId=` or `?from=&to=&minCapacityKg=` | – | 200 `VehicleDto[]` | 400 (BR-008, BR-009), 404 |
| GET | `/api/vehicles/{id}/reservations` | – | 200 `VehicleReservationDto[]` | 404 |
| POST | `/api/vehicles` | `CreateVehicleRequest` | 201 + `Location` | 400 (BR-009, duplicate registration) |
| PUT | `/api/vehicles/{id}` | `UpdateVehicleRequest` | 200 | 400, 404, 409 BR-010/BR-002/LIFECYCLE |
| GET | `/api/shipments?status=` | – | 200 `ShipmentDto[]` | 400 (invalid enum) |
| GET | `/api/shipments/{id}` | – | 200 `ShipmentDto` | 404 |
| GET | `/api/shipments/{id}/events` | – | 200 `TrackingEventDto[]` | 404 |
| POST | `/api/shipments/{id}/events` | `AddTrackingEventRequest` | 201 `TrackingEventDto`; exact `ShipmentDelayed` replay → 200 existing event | 400, 404, 409 LIFECYCLE |
| POST | `/api/shipments/{id}/deliver` | optional `DeliverShipmentRequest` | 200 `ShipmentDto` | 400, 404, 409 LIFECYCLE |
| GET | `/api/alerts?status=active` | – | 200 `DelayAlertDto[]` | 400 (unsupported status) |
| GET | `/api/settlements` | – | 200 `SettlementDto[]` | – |
| GET | `/api/settlements/{id}` | – | 200 `SettlementDto` | 404 |
| GET | `/api/dashboard/summary` | – | 200 `DashboardSummaryDto` | – |
| GET | `/health` | – | 200 Healthy/Degraded | 503 Unhealthy |
| GET | `/openapi/v1.json` | – | 200 (Development only) | – |

**Conventions that apply to every endpoint:**

- Any endpoint can also return **500** Problem Details.
- `{id}` must be an integer. Non-integer ids do not match a route and return 404.
- The `?status=` filters are optional and take enum names, for example `?status=Approved`; alerts support only `active`.
- **List ordering:**
  - orders by `createdAt` descending
  - vehicles by `registrationNumber`
  - reservations by `createdAt` descending
  - shipments by `startedAt` descending
  - events by `timestamp` ascending
  - active alerts by event `date` descending, then alert ID descending
  - settlements by `createdAt` descending
- There are no paging parameters.

## 2. Transport orders — `/api/transport-orders`

### `TransportOrderDto`

```json
{
  "id": 15, "orderNumber": "TO-2026-0015", "customerName": "Northwind Traders Polska Sp. z o.o.",
  "origin": "Kraków", "destination": "Warszawa", "cargoDescription": "Household appliances",
  "cargoWeightKg": 3500, "distanceKm": 295,
  "plannedPickupDate": "2027-01-18T07:00:00Z", "plannedDeliveryDate": "2027-01-19T15:00:00Z",
  "assignedVehicleId": null, "assignedVehicleRegistration": null,
  "status": "Approved", "cancellationReason": null, "shipmentId": null, "settlementId": null,
  "createdAt": "2026-12-01T09:00:00Z", "updatedAt": "2026-12-01T15:00:00Z"
}
```

(Seed order `TO-2026-0015` on a freshly seeded database.)

### Create / update — `SaveTransportOrderRequest`

| Field | Rules |
|---|---|
| `customerName`, `origin`, `destination` | required, max 200 |
| `cargoDescription` | required, max 500 |
| `cargoWeightKg`, `distanceKm` | must be > 0 (**BR-009**) |
| `plannedPickupDate`, `plannedDeliveryDate` | required; delivery must be after pickup (**BR-008**, reported on `plannedDeliveryDate`) |

**Create** (`POST`):

- The order always starts as `Draft`.
- `orderNumber` is generated as `TO-{current UTC year}-{next 4-digit sequence}`, inside a transaction.
- Returns `201 Created` with `Location: /api/transport-orders/{id}`.

**Update** (`PUT`):

- Only allowed in `Draft`. Any other status returns 409 `LIFECYCLE`.
- The order of checks is: 404, then 400 validation, then 409.

### Actions

| Action | Preconditions / effects | Errors |
|---|---|---|
| `approve` | `Draft` → `Approved` | 409 LIFECYCLE |
| `assign-vehicle` | Body: `{ "vehicleId": 1 }`. Runs in one transaction. **Check order:** `vehicleId > 0` (else 400, no ruleId) → order 404 → vehicle 404 → **BR-001** order must be `Approved` → **BR-010** vehicle not `Maintenance`/`OutOfService` → **BR-002** cargo ≤ capacity → **BR-003** no overlapping `Active` reservation. **Effects:** order `Assigned`; a new `Active` reservation `[plannedPickupDate, plannedDeliveryDate)`; vehicle `Available` → `Reserved` (other statuses unchanged); vehicle `Version` + 1. | 400, 404, 409 BR-001/010/002/003. A concurrent modification or the DB trigger also gives 409 BR-003. |
| `cancel` | Optional body `{ "reason": "Customer request" }`, max 500 characters. Allowed from `Draft`, `Approved`, `Assigned`; otherwise 409 **BR-005**. **Effects:** status `Cancelled`; reason stored trimmed, or `null` if blank; the active reservation becomes `Released` with `releasedAt` set; the vehicle goes `Reserved` → `Available` if it has no other active reservations. **`assignedVehicleId` is kept**, for history. | 400, 404, 409 BR-005 |
| `start-shipment` | No body. **Check order:** 404 → **BR-004** status must be `Assigned` with a vehicle → **BR-010** vehicle in service → **BR-003** vehicle not already carrying another `InTransit` shipment. **Effects:** a new shipment `InTransit` plus a `ShipmentStarted` event at the origin; order `InTransit`; vehicle `InTransit`. Returns `201` with `Location: /api/shipments/{id}`. | 404, 409 |
| `settlement` | Optional body (see below). **Check order:** 404 → 400 validation → **BR-007** a settlement already exists → **BR-006** order must be `Delivered`. **Effects:** a settlement is created and the order becomes `Settled`. Returns `201` with `Location: /api/settlements/{id}`. | 400 BR-009, 404, 409 BR-007/BR-006 |

### `CreateSettlementRequest` (optional body)

```json
{ "ratePerKm": 5.75, "additionalCharges": [ { "description": "Waiting time", "amount": 150.00 } ] }
```

**Request rules:**

- `ratePerKm` is optional. If given, it must be > 0 (**BR-009**).
- If omitted, the `FreightRate` of the assigned vehicle's type is used. If no rate can be determined, the API returns
  400 **BR-009** on `ratePerKm`.
- Each charge needs a `description` (required, max 200) and an `amount` > 0 after rounding (**BR-009**).
- An empty body (`{}`), or no body at all, is valid.

**Calculation:**

- `baseCost = round(distanceKm × ratePerKm, 2)`
- `additionalChargesTotal = Σ round(amount, 2)`
- `totalCost = baseCost + additionalChargesTotal`
- Rounding is `AwayFromZero`, and the currency is `PLN`.

## 3. Vehicles — `/api/vehicles`

`VehicleDto`: `id, registrationNumber, manufacturer, model, vehicleType, maxCapacityKg, status, createdAt, updatedAt`.
The concurrency token `Version` is not exposed.

### Create — `CreateVehicleRequest`

```json
{ "registrationNumber": "wx 1234a", "manufacturer": "Volvo", "model": "FH", "vehicleType": "HeavyTruck", "maxCapacityKg": 24000 }
```

- **Field rules:**
  - `registrationNumber`: required, max 20. It is normalised to upper case (`WX 1234A`) and must be unique.
  - `manufacturer`, `model`: required, max 100.
  - `vehicleType`: required.
  - `maxCapacityKg`: must be > 0 (**BR-009**).
- **Duplicate registration:** returns **400** with a field error on `registrationNumber` and no ruleId.
- **Status:** a new vehicle is always `Available`.
- **Response:** `201` with `Location`.

### Update — `UpdateVehicleRequest` (all fields above plus `status`, required)

Checks run in this order:

1. 404, then 400 validation, including the duplicate-registration check.
2. `status` = `Reserved` or `InTransit`, when different from the current status → **400** on `status`. These states
   are managed by the system.
3. If the status changes:
   - **409 BR-010** when the vehicle is `Reserved`/`InTransit` or has an active reservation, and the target is
     `Maintenance`/`OutOfService`.
   - **409 LIFECYCLE** when the vehicle is currently `Reserved`/`InTransit` and the target is any other state, for
     example `Available`.
4. **409 BR-002** when `maxCapacityKg` drops below the cargo weight of an order the vehicle is actively reserved for.

The allowed manual transitions are therefore between `Available`, `Maintenance` and `OutOfService`, for a vehicle
without commitments.

### Available vehicles — `GET /api/vehicles/available`

There are two modes:

1. **`?transportOrderId=15`.** Uses the order's `[plannedPickupDate, plannedDeliveryDate)` period and its
   `cargoWeightKg` as the minimum capacity, and ignores the order's own reservations.
   - Unknown order → 404.
   - The order status is not checked.
2. **`?from=2026-12-10T08:00:00Z&to=2026-12-10T18:00:00Z&minCapacityKg=1000`.**
   - `from` and `to` are required:
     - neither given → 400 on field `transportOrderId`;
     - only one given → 400 on the missing field;
     - `to <= from` → 400 **BR-008** on field `to`.
   - `minCapacityKg` is optional. Values ≥ 0 are allowed; a negative value → 400 **BR-009**.

**What is returned:** vehicles whose status is not `Maintenance`/`OutOfService`, that have **no overlapping
`Active` reservation** in the period, and whose `maxCapacityKg` is at least the minimum.

- A `Reserved` or `InTransit` vehicle can therefore appear for a non-overlapping period.
- Results are sorted by capacity, then by registration.

`GET /api/vehicles/{id}/reservations` returns the vehicle's reservation history as `VehicleReservationDto[]` with
these fields: `id, vehicleId, transportOrderId, orderNumber, startsAt, endsAt, status, createdAt, releasedAt`.

## 4. Shipments and tracking — `/api/shipments`

- **`ShipmentDto`** fields: `id, transportOrderId, orderNumber, customerName, vehicleId, vehicleRegistration, origin,
  destination, status, startedAt, deliveredAt, lastEventType, lastEventAt`.
- **`TrackingEventDto`** fields: `id, shipmentId, eventType, location, description, timestamp`.

### Add a tracking event — `POST /api/shipments/{id}/events`

```json
{ "eventType": "LocationUpdated", "location": "Łódź", "description": "Passing Łódź ring road", "timestamp": "2026-12-10T12:00:00Z" }
```

**Field rules:**

- `eventType` is required and must be one of `VehicleDeparted`, `LocationUpdated` or `ShipmentDelayed`.
  `ShipmentStarted` and `ShipmentDelivered` are system-generated, so using them → 400 with no ruleId.
- `location` is required, max 200.
- `description` is optional, max 1000.
- `timestamp` is optional and defaults to now (UTC) for `VehicleDeparted` and `LocationUpdated`; it is required for
  `ShipmentDelayed` and normalized to UTC.

**Check order:** 404 → 400 → 409 `LIFECYCLE` if the shipment is not `InTransit`.

**Response:** A new event returns 201 with `Location: /api/shipments/{id}/events`. For `ShipmentDelayed`, the replay
identity is `shipmentId`, `eventType`, `location`, `description` and normalized `timestamp`; an exact match returns
the existing `TrackingEventDto` with 200 and adds no duplicate event or alert. Successful replay is not an error and
has no `ruleId`. A different delay event is recorded normally; if an alert is already open for its order, the alert's
first source event and copied description are preserved. The event and first linked open alert are persisted
atomically. Blank descriptions use `Shipment delay reported` on the alert. The existing required-location,
max-length, unknown-shipment and `InTransit` lifecycle checks continue to apply.

### Deliver — `POST /api/shipments/{id}/deliver`

The body is optional: `{ "location": "Kraków", "description": "Delivered to ramp 3" }`, with max lengths 200 and 1000.

- **Check order:** 404 → 400 → 409 `LIFECYCLE` if the shipment is not `InTransit`.
- **Effects:**
  - The shipment becomes `Delivered` with `deliveredAt` set, and the order becomes `Delivered`.
  - A `ShipmentDelivered` event is added. Its location defaults to the destination, and its description defaults
    to "Shipment delivered to consignee in {destination}.".
  - The active reservation becomes `Completed`.
  - The vehicle becomes `Reserved` if it has other active reservations, otherwise `Available`.

### Active delay alerts — `GET /api/alerts?status=active`

Returns an array of alerts with `id`, `transportOrderId`, `shipmentId`, `sourceEventId`, `description`, `date`
and `status`. `date` is the source event's UTC timestamp; `status` is `"Open"` for all active alerts in this
release. An empty list is `[]`. The filter defaults to `active`; other values return 400.

## 5. Settlements — `/api/settlements`

These endpoints are read-only; settlements are created through `POST /api/transport-orders/{id}/settlement`.

`SettlementDto` fields:

- `id, transportOrderId, orderNumber, customerName`
- `distanceKm, ratePerKm, baseCost, additionalChargesTotal, totalCost, currency`
- `createdAt`
- `additionalCharges[]`, each with `{ id, description, amount }`

## 6. Dashboard and health

`GET /api/dashboard/summary`:

```json
{
  "totalTransportOrders": 20, "draftOrders": 3, "approvedOrders": 3,
  "activeShipments": 5, "deliveredShipments": 5, "availableVehicles": 3,
  "totalTransportCosts": 4089.50, "currency": "PLN",
  "recentTransportOrders": [ /* 5 newest TransportOrderDto */ ]
}
```

These values are for a freshly seeded database. The counters mean:

- `activeShipments`: shipments with status `InTransit`.
- `deliveredShipments`: shipments with status `Delivered`, which includes those of settled orders.
- `availableVehicles`: vehicles with status `Available`.
- `totalTransportCosts`: the sum of all settlement `totalCost` values.

`GET /health` returns 200 when the status is Healthy or Degraded, and 503 when it is Unhealthy:

```json
{ "status": "Healthy", "checks": [ { "name": "database", "status": "Healthy", "description": "Database is reachable." } ] }
```

## 7. Errors — Problem Details

All errors use `application/problem+json`, enriched with `instance` (the request path) and `traceId`.
Business rule errors also carry a **`ruleId`** extension.

| Status | Title | Source | `ruleId` |
|---|---|---|---|
| 400 | `One or more validation errors occurred.` | `RequestValidationException`; adds `errors: { field: [messages] }` with camelCase field names | optional: `BR-008`, `BR-009` |
| 400 | `One or more validation errors occurred.` | ASP.NET model binding (malformed JSON, wrong types, invalid enum) | none |
| 404 | `Resource not found.` | `NotFoundException`. Unknown routes return title `Not Found` with no detail. | none |
| 409 | `Business rule violation.` | `BusinessRuleViolationException` or `InvalidStatusTransitionException` carrying a BR ruleId; DB trigger; unique index | `BR-001` … `BR-007`, `BR-010` |
| 409 | `Invalid status transition.` | Any 409 whose ruleId is `LIFECYCLE` | `LIFECYCLE` |
| 409 | `Concurrency conflict.` | `DbUpdateConcurrencyException` (vehicle `Version`) | `BR-003` |
| 500 | `An unexpected error occurred.` | Unhandled exception; details are only in the server log | none |

For a 400 with a rule, `detail` is `"The request violates business rule BR-00x."`; without one, it is
`"The request contains invalid data."`. For a 409, `detail` contains the business message.

### ruleId values

| ruleId | Meaning | Typical endpoint / status |
|---|---|---|
| `BR-001` | Only `Approved` orders can get a vehicle | assign-vehicle → 409 |
| `BR-002` | Cargo weight exceeds vehicle capacity | assign-vehicle, vehicle PUT (capacity decrease) → 409 |
| `BR-003` | Overlapping reservation, concurrent conflict, or vehicle already in another shipment | assign-vehicle, start-shipment → 409 |
| `BR-004` | Shipment requires an `Assigned` order with a vehicle | start-shipment → 409 |
| `BR-005` | Cancellation is allowed only before the shipment starts | cancel → 409 |
| `BR-006` | Settlement requires a `Delivered` order | settlement → 409 |
| `BR-007` | Only one settlement per order | settlement → 409 |
| `BR-008` | Delivery date/time must be after pickup | orders POST/PUT, available → 400 |
| `BR-009` | Weight, distance, capacity, rate and charge amounts must be positive | orders, vehicles, available, settlement → 400 |
| `BR-010` | Vehicle in `Maintenance`/`OutOfService` cannot be assigned or used; a committed vehicle cannot be sent to maintenance | assign-vehicle, start-shipment, vehicle PUT → 409 |
| `LIFECYCLE` | Any other invalid status transition | PUT order, approve, add event, deliver, vehicle PUT → 409 |

### Examples

```http
POST http://localhost:5080/api/transport-orders/18/assign-vehicle
Content-Type: application/json

{ "vehicleId": 1 }
```

```json
HTTP/1.1 409 Conflict
Content-Type: application/problem+json

{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Business rule violation.",
  "status": 409,
  "detail": "A vehicle can be assigned only to an Approved transport order; TO-2026-0018 is Draft.",
  "instance": "/api/transport-orders/18/assign-vehicle",
  "ruleId": "BR-001",
  "traceId": "00-…"
}
```

Clients should rely on `status` and `ruleId` rather than on the `detail` text.

```json
HTTP/1.1 400 Bad Request

{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "detail": "The request violates business rule BR-008.",
  "errors": { "plannedDeliveryDate": [ "The planned delivery date must be later than the planned pickup date." ] },
  "ruleId": "BR-008",
  "instance": "/api/transport-orders",
  "traceId": "00-…"
}
```

### PowerShell examples

```powershell
Invoke-RestMethod http://localhost:5080/health
Invoke-RestMethod "http://localhost:5080/api/transport-orders?status=Approved"
Invoke-RestMethod "http://localhost:5080/api/vehicles/available?transportOrderId=15"
Invoke-RestMethod -Method Post -ContentType 'application/json' `
  -Uri http://localhost:5080/api/transport-orders/15/assign-vehicle -Body '{"vehicleId":3}'   # PO 203KC, 6 000 kg
```

These examples modify data. Reset the database with `scripts\reset-database.ps1` when needed.
