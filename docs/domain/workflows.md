# Transport management workflows

This is an as-is trace of the user-facing workflows from Angular component to HTTP, business service, persistence
boundary, EF Core/SQLite, and back. The sequence diagrams show persistence calls schematically; exact service
methods and endpoint contracts are tabulated below. Dates are normalized as UTC in the business layer and
`TmsDbContext` applies UTC converters (`src/Tms.Core/Services/TransportOrderService.cs:185-218`,
`src/Tms.Infrastructure/Persistence/TmsDbContext.cs:34-37`).

## Workflow trace index

| Workflow | Angular component → API service | Controller → service | Persisted behavior and response |
|---|---|---|---|
| Create order | `OrderForm.submit()` calls `TransportOrdersService.create()`; edit calls `update()` (`frontend/src/app/features/transport-orders/order-form.ts:120-161`, `frontend/src/app/core/api/transport-orders.service.ts:26-31`) | `POST /api/transport-orders` → `TransportOrdersController.Create` → `TransportOrderService.CreateAsync`; `PUT /api/transport-orders/{id}` → `Update` → `UpdateAsync` (`src/Tms.Api/Controllers/TransportOrdersController.cs:31-47`, `src/Tms.Core/Services/TransportOrderService.cs:45-99`) | Validates fields/dates; create generates a yearly order number, creates `Draft`, saves transactionally. Returns DTO with `201`; edit is Draft-only and returns DTO with `200`. The component shows success and navigates to the order detail (`src/Tms.Api/Controllers/TransportOrdersController.cs:34-38`, `frontend/src/app/features/transport-orders/order-form.ts:142-151`). |
| Approval | `OrderDetails.approve()` → `TransportOrdersService.approve()` (`frontend/src/app/features/transport-orders/order-details.ts:92-94`, `frontend/src/app/core/api/transport-orders.service.ts:34-36`) | `POST /api/transport-orders/{id}/approve` → `Approve` → `TransportOrderService.ApproveAsync` (`src/Tms.Api/Controllers/TransportOrdersController.cs:49-53`, `src/Tms.Core/Services/TransportOrderService.cs:101-109`) | Lifecycle method changes `Draft` to `Approved`; saves and maps the order DTO. `200`; component updates its order and notifies success (`src/Tms.Core/Models/TransportOrder.cs:81-86`, `frontend/src/app/features/transport-orders/order-details.ts:153-168`). |
| Assignment/reservation | `OrderDetails` requests order-specific availability, then submits selected vehicle (`frontend/src/app/features/transport-orders/order-details.ts:98-127`, `frontend/src/app/core/api/vehicles.service.ts:36-47`, `frontend/src/app/core/api/transport-orders.service.ts:38-40`) | `GET /api/vehicles/available?transportOrderId=…` → `VehiclesController.GetAvailable` → `VehicleAssignmentService.GetAvailableVehiclesForOrderAsync`; `POST /api/transport-orders/{id}/assign-vehicle` → `TransportOrdersController.AssignVehicle` → `AssignVehicleAsync` (`src/Tms.Api/Controllers/VehiclesController.cs:25-54`, `src/Tms.Api/Controllers/TransportOrdersController.cs:56-62`, `src/Tms.Core/Services/VehicleAssignmentService.cs:22-72`, `112-158`) | Availability checks active overlap, vehicle serviceability and capacity. Assignment transaction updates order and vehicle and adds an `Active` `VehicleReservation` over the planned half-open interval. Returns `VehicleDto[]` for search and then `TransportOrderDto` with `200` after assignment. |
| Shipment start | `OrderDetails.startShipment()` → `TransportOrdersService.startShipment()` (`frontend/src/app/features/transport-orders/order-details.ts:140-150`, `frontend/src/app/core/api/transport-orders.service.ts:47-49`) | `POST /api/transport-orders/{id}/start-shipment` → `TransportOrdersController.StartShipment` → `ShipmentService.StartShipmentAsync` (`src/Tms.Api/Controllers/TransportOrdersController.cs:76-84`, `src/Tms.Core/Services/ShipmentService.cs:67-128`) | Requires an Assigned order and serviceable vehicle; checks for another in-transit shipment. One transaction moves order to `InTransit`, creates shipment and `ShipmentStarted` tracking row, marks vehicle `InTransit`, then returns `201 ShipmentDto`. The UI navigates to tracking. |
| Delivery | `ShipmentDetails.deliver()` → `ShipmentsService.deliver()` (`frontend/src/app/features/tracking/shipment-details.ts:139-162`, `frontend/src/app/core/api/shipments.service.ts:35-37`) | `POST /api/shipments/{id}/deliver` → `ShipmentsController.Deliver` → `ShipmentService.DeliverAsync` (`src/Tms.Api/Controllers/ShipmentsController.cs:45-54`, `src/Tms.Core/Services/ShipmentService.cs:184-242`) | One transaction moves order/shipment to `Delivered`, adds `ShipmentDelivered`, completes active reservation, makes vehicle `Available` or leaves it `Reserved` if another active reservation exists. Returns `200 ShipmentDto`; UI reloads shipment and event list. |
| Settlement | `SettlementForm.submit()` → `SettlementsService.create()` (`frontend/src/app/features/settlements/settlement-form.ts:122-158`, `frontend/src/app/core/api/settlements.service.ts:20-25`) | `POST /api/transport-orders/{id}/settlement` → `TransportOrdersController.CreateSettlement` → `SettlementService.CreateAsync` (`src/Tms.Api/Controllers/TransportOrdersController.cs:87-100`, `src/Tms.Core/Services/SettlementService.cs:36-87`) | Requires Delivered order; computes rounded base cost plus charges, inserts settlement, moves order to `Settled` in one transaction. Returns `201 SettlementDto`; UI navigates to settlement detail. |
| Cancellation | `OrderDetails.confirmCancel()` → `TransportOrdersService.cancel()` (`frontend/src/app/features/transport-orders/order-details.ts:130-136`, `frontend/src/app/core/api/transport-orders.service.ts:42-45`) | `POST /api/transport-orders/{id}/cancel` → `TransportOrdersController.Cancel` → `TransportOrderService.CancelAsync` (`src/Tms.Api/Controllers/TransportOrdersController.cs:65-73`, `src/Tms.Core/Services/TransportOrderService.cs:112-153`) | Only Draft/Approved/Assigned orders are cancellable. One transaction changes order to Cancelled, releases any Active reservation and may set the vehicle Available. Returns `200 TransportOrderDto`. |
| Dashboard | `Dashboard.ngOnInit()` / `load()` → `DashboardService.summary()` (`frontend/src/app/features/dashboard/dashboard.ts:16-40`, `frontend/src/app/core/api/dashboard.service.ts:9-13`) | `GET /api/dashboard/summary` → `DashboardController.GetSummary` → `DashboardService.GetSummaryAsync` (`src/Tms.Api/Controllers/DashboardController.cs:8-15`, `src/Tms.Core/Services/DashboardService.cs:13-37`) | Queries order status totals, in-transit/delivered shipments, available vehicles, settlement costs and five recent orders; returns `200 DashboardSummaryDto`. This is a read path, not a subscription/push update. |

The lifecycle transitions are methods on the `TransportOrder` entity rather than free status assignments:
approve, assign, start, deliver, settle and cancel are guarded by expected status (`src/Tms.Core/Models/TransportOrder.cs:81-165`).
The following sequence diagrams show each user interaction through SQLite and the returned DTO.

## Creation, approval and cancellation

```mermaid
sequenceDiagram
    autonumber
    participant User as User
    participant Form as OrderForm / OrderDetails
    participant API as TransportOrdersService
    participant Ctrl as TransportOrdersController
    participant Svc as TransportOrderService
    participant Port as ITmsDbContext
    participant EF as TmsDbContext / EF Core
    participant DB as SQLite
    User->>Form: submit order fields
    Form->>API: create(request)
    API->>Ctrl: POST /api/transport-orders
    Ctrl->>Svc: CreateAsync(request)
    Svc->>Svc: validate, normalize dates, generate order number
    Svc->>Port: begin transaction; add Draft order
    Port->>EF: Add + SaveChanges + commit
    EF->>DB: INSERT TransportOrders
    DB-->>EF: generated id
    EF-->>Svc: persisted order
    Svc-->>Ctrl: TransportOrderDto
    Ctrl-->>API: 201 CreatedAtAction(GetById), JSON
    API-->>Form: DTO; show success and navigate to details
    User->>Form: approve
    Form->>API: approve(id)
    API->>Ctrl: POST /api/transport-orders/{id}/approve
    Ctrl->>Svc: ApproveAsync(id)
    Svc->>Port: load order; Approve(now); SaveChanges
    Port->>EF: query + SaveChanges
    EF->>DB: SELECT / UPDATE TransportOrders
    DB-->>EF: updated row
    Svc-->>Ctrl: TransportOrderDto
    Ctrl-->>API: 200 JSON; Form updates status
    User->>Form: cancel eligible order (optional reason)
    Form->>API: cancel(id, reason)
    API->>Ctrl: POST /api/transport-orders/{id}/cancel
    Ctrl->>Svc: CancelAsync(id, request)
    Svc->>Port: transaction; cancel order; release active reservation
    Port->>EF: SaveChanges + commit
    EF->>DB: UPDATE TransportOrders / VehicleReservations / Vehicles
    DB-->>EF: committed rows
    Svc-->>Ctrl: TransportOrderDto
    Ctrl-->>API: 200 JSON; Form updates status
```

The edit path is Draft-only and also saves through `PersistenceGuard.SaveAsync`; creation and cancellation use the
transactional guard (`src/Tms.Core/Services/TransportOrderService.cs:45-99`, `112-153`). Creation returns
`CreatedAtAction(GetById, ...)`; approval/cancellation return the service DTO directly
(`src/Tms.Api/Controllers/TransportOrdersController.cs:34-38`, `49-73`).

## Vehicle availability and assignment

```mermaid
sequenceDiagram
    autonumber
    participant User as User
    participant UI as OrderDetails
    participant VA as VehiclesService
    participant VC as VehiclesController
    participant TA as TransportOrdersService
    participant TC as TransportOrdersController
    participant Svc as VehicleAssignmentService
    participant Port as ITmsDbContext
    participant EF as TmsDbContext / EF Core
    participant DB as SQLite
    User->>UI: open assignment dialog
    UI->>VA: available({transportOrderId})
    VA->>VC: GET /api/vehicles/available?transportOrderId={id}
    VC->>Svc: GetAvailableVehiclesForOrderAsync(id)
    Svc->>Port: read order, reservations and vehicles
    Port->>EF: AsNoTracking queries
    EF->>DB: SELECT TransportOrders / VehicleReservations / Vehicles
    DB-->>Svc: candidate entities
    Svc-->>VC: VehicleDto[]
    VC-->>VA: 200 JSON
    VA-->>UI: display eligible vehicles
    User->>UI: choose vehicle and assign
    UI->>TA: assignVehicle(orderId, vehicleId)
    TA->>TC: POST /api/transport-orders/{id}/assign-vehicle
    TC->>Svc: AssignVehicleAsync(id, request)
    Svc->>Port: transaction; validate; assign order; add Active reservation
    Svc->>Port: set vehicle Reserved when Available; touch concurrency version
    Port->>EF: SaveChanges + commit
    EF->>DB: UPDATE TransportOrders / Vehicles; INSERT VehicleReservations
    DB-->>EF: commit or overlap constraint failure
    Svc-->>TC: TransportOrderDto
    TC-->>TA: 200 JSON
    TA-->>UI: update order and notify success
```

Availability excludes non-service vehicles and vehicles with a conflicting active reservation, then compares capacity
in memory because SQLite stores EF decimals as text (`src/Tms.Core/Services/VehicleAssignmentService.cs:128-158`).
Assignment repeats service, capacity and overlap validation before writing; overlap is guarded by service checks,
`Vehicle.Version` concurrency, and SQLite triggers (`src/Tms.Core/Services/VehicleAssignmentService.cs:22-72`,
`src/Tms.Infrastructure/Persistence/Configurations/VehicleConfiguration.cs:23-26`,
`src/Tms.Infrastructure/Persistence/ReservationOverlapTriggerSql.cs:5-42`). `PersistenceGuard` translates
concurrency/trigger failures to the overlap business-rule exception (`src/Tms.Core/Services/PersistenceGuard.cs:20-49`).

## Shipment start and delivery

```mermaid
sequenceDiagram
    autonumber
    participant User as User
    participant UI as OrderDetails / ShipmentDetails
    participant OA as TransportOrdersService
    participant SA as ShipmentsService
    participant OC as TransportOrdersController
    participant SC as ShipmentsController
    participant Svc as ShipmentService
    participant Port as ITmsDbContext
    participant EF as TmsDbContext / EF Core
    participant DB as SQLite
    User->>UI: start assigned order
    UI->>OA: startShipment(orderId)
    OA->>OC: POST /api/transport-orders/{id}/start-shipment
    OC->>Svc: StartShipmentAsync(orderId)
    Svc->>Port: transaction; load order, vehicle and shipment
    Port->>EF: query
    EF->>DB: SELECT TransportOrders / Vehicles / Shipments
    DB-->>Svc: entity graph
    Svc->>Svc: verify status, serviceability and no in-transit shipment
    Svc->>Port: move order InTransit; add Shipment + ShipmentStarted; set vehicle InTransit
    Port->>EF: SaveChanges + commit
    EF->>DB: INSERT Shipments / TrackingEvents; UPDATE order and vehicle
    DB-->>Svc: committed rows
    Svc-->>OC: ShipmentDto
    OC-->>OA: 201 CreatedAtAction(Shipments.GetById), JSON
    OA-->>UI: navigate to tracking detail
    User->>UI: deliver shipment
    UI->>SA: deliver(shipmentId, optional location/description)
    SA->>SC: POST /api/shipments/{id}/deliver
    SC->>Svc: DeliverAsync(shipmentId, request)
    Svc->>Port: transaction; load shipment graph; mark order/shipment Delivered
    Svc->>Port: add ShipmentDelivered; complete reservation; update vehicle
    Port->>EF: SaveChanges + commit
    EF->>DB: UPDATE order, shipment, reservation, vehicle; INSERT TrackingEvents
    DB-->>Svc: committed rows
    Svc-->>SC: ShipmentDto
    SC-->>SA: 200 JSON
    SA-->>UI: show success and reload shipment/events
```

Start and delivery are atomic multi-entity transactions. A new shipment contains a system tracking record
`ShipmentStarted`; delivery adds `ShipmentDelivered`, completes the active reservation, and makes the vehicle
available unless another active reservation remains (`src/Tms.Core/Services/ShipmentService.cs:67-128`,
`184-242`). Delivery uses the shipment endpoint and returns an updated `ShipmentDto`
(`src/Tms.Api/Controllers/ShipmentsController.cs:45-54`).

## Settlement

```mermaid
sequenceDiagram
    autonumber
    participant User as User
    participant UI as SettlementForm
    participant API as SettlementsService
    participant Ctrl as TransportOrdersController
    participant Svc as SettlementService
    participant Port as ITmsDbContext
    participant EF as TmsDbContext / EF Core
    participant DB as SQLite
    User->>UI: submit optional rate and charges
    UI->>API: create(transportOrderId, request)
    API->>Ctrl: POST /api/transport-orders/{id}/settlement
    Ctrl->>Svc: CreateAsync(id, request)
    Svc->>Port: transaction; read order and assigned vehicle
    Port->>EF: SELECT order; optional FreightRate lookup
    EF->>DB: SELECT TransportOrders / FreightRates
    DB-->>Svc: order and optional default rate
    Svc->>Svc: validate; calculate rounded base + charges + total
    Svc->>Port: add Settlement; mark order Settled
    Port->>EF: SaveChanges + commit
    EF->>DB: INSERT Settlements / AdditionalCharges; UPDATE TransportOrders
    DB-->>Svc: committed rows
    Svc-->>Ctrl: SettlementDto
    Ctrl-->>API: 201 CreatedAtAction(Settlements.GetById), JSON
    API-->>UI: show success and navigate to settlement details
```

Backend calculation is authoritative: `BaseCost = round(DistanceKm × RatePerKm)`, charges are rounded to two
decimals, and total is their sum; omitted rate resolves from the assigned vehicle's freight rate
(`src/Tms.Core/Services/SettlementService.cs:36-112`). The form's preview is presentation-only
(`frontend/src/app/features/settlements/settlement-form.ts:72-92`). The EF model declares a unique index on
`Settlements.TransportOrderId`; migration `MakeSettlementTransportOrderIdUnique` creates it in the database. A repeated
settlement request returns `409` with `ruleId: SINGLE_SETTLEMENT`
(`src/Tms.Infrastructure/Persistence/Configurations/SettlementConfiguration.cs:14-26`,
`src/Tms.Infrastructure/Migrations/20261206174034_MakeSettlementTransportOrderIdUnique.cs`). See
[DEF-001](../analysis/suspected-defects.md#def-001-settlement-uniqueness-not-enforced-by-initial-migration).

## Dashboard

```mermaid
sequenceDiagram
    autonumber
    participant UI as Dashboard
    participant API as DashboardService (Angular)
    participant Ctrl as DashboardController
    participant Svc as DashboardService (Core)
    participant Port as ITmsDbContext
    participant EF as TmsDbContext / EF Core
    participant DB as SQLite
    UI->>API: summary() on initialization / refresh
    API->>Ctrl: GET /api/dashboard/summary
    Ctrl->>Svc: GetSummaryAsync()
    Svc->>Port: query orders, shipments, vehicles, settlements
    Port->>EF: grouped counts, counts, projections, recent-order query
    EF->>DB: SELECT workflow tables
    DB-->>Svc: rows and counts
    Svc->>Svc: aggregate settlement decimal costs in memory
    Svc-->>Ctrl: DashboardSummaryDto
    Ctrl-->>API: 200 JSON
    API-->>UI: update summary signal
```

Dashboard data is fetched on component initialization and on an explicit load; no live update subscription is shown
(`frontend/src/app/features/dashboard/dashboard.ts:16-40`). Order counts, shipment counts, vehicle availability and
five recent orders are queried from current persisted rows; settlement decimals are fetched and summed in memory
because SQLite cannot perform the EF decimal `SUM` server-side (`src/Tms.Core/Services/DashboardService.cs:13-37`).

## Tracking records, events and integrations

The workflow has a persisted `TrackingEvent` entity related to a shipment
(`src/Tms.Core/Models/TrackingEvent.cs:5-20`). Shipment start/delivery create system event types; the UI may
add only `VehicleDeparted`, `LocationUpdated` or `ShipmentDelayed`, and the service rejects other event types
(`src/Tms.Core/Services/ShipmentService.cs:18-22`, `131-181`). Manual event creation saves a `TrackingEvent` and
returns its DTO with `201` (`src/Tms.Api/Controllers/ShipmentsController.cs:32-42`).

In the workflow methods and DI/startup registration inspected here, these records are written directly through
`ITmsDbContext`, while `ILogger` calls are diagnostic logging; no outbound event publisher, outbox, webhook, or
integration client is present in those paths (`src/Tms.Core/Services/ShipmentService.cs:67-181`,
`src/Tms.Core/Services/TransportOrderService.cs:45-153`,
`src/Tms.Api/Configuration/PersistenceConfiguration.cs:33-41`,
`src/Tms.Api/Program.cs:8-40`). This observation is limited to the inspected workflows and registration, not a
claim about uninspected code.

## Error behavior across workflows

Validation errors return `400` with field-keyed `errors` and optional `ruleId`; missing entities return `404`;
invalid lifecycle/business rules and translated concurrency/uniqueness constraints return `409` with `ruleId`.
Problem responses include `traceId`; the Angular interceptor parses them as `ApiError`, with global toasts for
network/5xx failures and contextual feature handling for 4xx (`src/Tms.Api/Middleware/TmsExceptionHandler.cs:36-123`,
`src/Tms.Api/Configuration/ApiConfiguration.cs:22-31`,
`frontend/src/app/core/errors/error.interceptor.ts:7-24`).
