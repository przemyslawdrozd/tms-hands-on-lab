# API overview

## Scope and request path

This is an as-is guide to the HTTP/API path used by the Angular workflows. The browser calls relative `/api/...`
URLs through `apiUrl()`; the Angular development proxy forwards `/api` to `http://localhost:5080`
(`frontend/src/app/core/api/api-url.ts:3-5`, `frontend/proxy.conf.json:2-5`). ASP.NET Core maps controllers and
the exception handler in `src/Tms.Api/Program.cs:31-40`. Controllers call scoped services registered in
`src/Tms.Api/Configuration/PersistenceConfiguration.cs:33-41`; those services use the Core
`ITmsDbContext` interface (`src/Tms.Core/Interfaces/ITmsDbContext.cs:8-32`). `TmsDbContext` implements that
interface and provides EF Core `DbSet`s and transactions (`src/Tms.Infrastructure/Persistence/TmsDbContext.cs:8-37`).
The configured provider is SQLite (`src/Tms.Api/Configuration/PersistenceConfiguration.cs:15-26`).

```mermaid
sequenceDiagram
    autonumber
    participant UI as Angular component
    participant Client as Angular API service
    participant HTTP as ASP.NET Core controller
    participant Svc as Core business service
    participant Port as ITmsDbContext
    participant EF as TmsDbContext / EF Core
    participant DB as SQLite
    UI->>Client: invoke typed API method
    Client->>HTTP: relative /api/... HTTP request
    HTTP->>Svc: call workflow method
    Svc->>Port: query/add/update entities
    Port->>EF: DbSet, SaveChanges, transaction
    EF->>DB: SQL reads/writes
    DB-->>EF: rows / generated keys / constraint result
    EF-->>Port: entities / persistence result
    Port-->>Svc: query result
    Svc-->>HTTP: DTO (entity mapped after read/write)
    HTTP-->>Client: JSON response (200 or 201)
    Client-->>UI: typed observable result
```

The diagram is a common path, not a claim that every request performs a write. Read services generally use
`AsNoTracking()` and `WithDetails()` before mapping entity data to DTOs
(`src/Tms.Core/Services/QueryExtensions.cs:9-23` and `src/Tms.Core/Services/DtoMapper.cs:7-96`).
Multi-entity changes use explicit EF transactions; `PersistenceGuard` saves and commits, translating optimistic
concurrency failures and recognized database constraints to business exceptions
(`src/Tms.Core/Services/PersistenceGuard.cs:11-59`).

## HTTP surface

All routes below are under `/api`; response DTOs and status codes are those declared/returned by the controllers.
The workflow calls listed here are traced in [Workflows](../domain/workflows.md).

| Area | Endpoint | Purpose and success response |
|---|---|---|
| Transport orders | `GET /transport-orders[?status=…]` | List orders, `200 TransportOrderDto[]` |
| | `GET /transport-orders/{id}` | Read order, `200 TransportOrderDto` |
| | `POST /transport-orders` | Create Draft order, `201 TransportOrderDto` |
| | `PUT /transport-orders/{id}` | Edit Draft order, `200 TransportOrderDto` |
| | `POST /transport-orders/{id}/approve` | Approve order, `200 TransportOrderDto` |
| | `POST /transport-orders/{id}/assign-vehicle` | Assign vehicle and reserve period, `200 TransportOrderDto` |
| | `POST /transport-orders/{id}/cancel` | Cancel eligible order and release active reservation, `200 TransportOrderDto` |
| | `POST /transport-orders/{id}/start-shipment` | Start shipment, `201 ShipmentDto` |
| | `POST /transport-orders/{id}/settlement` | Create settlement, `201 SettlementDto` |
| Vehicles | `GET /vehicles/available?transportOrderId={id}` | Find eligible vehicles for that order, `200 VehicleDto[]` |
| | `GET /vehicles/available?from=…&to=…[&minCapacityKg=…]` | Find vehicles for a period, `200 VehicleDto[]` |
| | `GET /vehicles/{id}/reservations` | Read reservations, `200 VehicleReservationDto[]` |
| | `GET /vehicles[?status=…]`, `GET /vehicles/{id}` | List/read vehicles, `200 VehicleDto[]` / `200 VehicleDto` |
| | `POST /vehicles`, `PUT /vehicles/{id}` | Create/update vehicle, `201 VehicleDto` / `200 VehicleDto` |
| Shipments | `GET /shipments[?status=…]`, `GET /shipments/{id}` | List/read shipments, `200 ShipmentDto[]` / `200 ShipmentDto` |
| | `GET /shipments/{id}/events` | Read tracking records in timestamp order, `200 TrackingEventDto[]` |
| | `POST /shipments/{id}/events` | Add a manual tracking record, `201 TrackingEventDto` |
| | `POST /shipments/{id}/deliver` | Mark shipment delivered, `200 ShipmentDto` |
| Settlements | `GET /settlements`, `GET /settlements/{id}` | List/read settlements, `200 SettlementDto[]` / `200 SettlementDto` |
| Dashboard | `GET /dashboard/summary` | Read aggregate summary, `200 DashboardSummaryDto` |
| Health | `GET /health` | Database health report; healthy/degraded `200`, unhealthy `503` |

Controller routes, action declarations, response types and `CreatedAtAction` behavior are in
`src/Tms.Api/Controllers/TransportOrdersController.cs:10-100`,
`src/Tms.Api/Controllers/VehiclesController.cs:10-77`,
`src/Tms.Api/Controllers/ShipmentsController.cs:10-54`,
`src/Tms.Api/Controllers/SettlementsController.cs:8-21`,
`src/Tms.Api/Controllers/DashboardController.cs:8-15`; health behavior is in
`src/Tms.Api/Configuration/ApiConfiguration.cs:50-65`.

## Wire contract and errors

- JSON property names are camelCase and enums serialize as strings
  (`src/Tms.Api/Configuration/ApiConfiguration.cs:66-70`). The principal response contracts are
  `TransportOrderDto`, `ShipmentDto`/`TrackingEventDto`, `SettlementDto`, and `DashboardSummaryDto`
  (`src/Tms.Core/DTOs/TransportOrderDtos.cs:5-43`, `src/Tms.Core/DTOs/ShipmentDtos.cs:5-43`,
  `src/Tms.Core/DTOs/SettlementDtos.cs:5-38`, `src/Tms.Core/DTOs/DashboardDtos.cs:3-14`).
- Errors use RFC 9457 `ProblemDetails`; API customization supplies the request path as `instance` and a `traceId`
  (`src/Tms.Api/Configuration/ApiConfiguration.cs:22-31`). The centralized handler maps validation to `400`
  `ValidationProblemDetails` with field `errors` and optional `ruleId`; missing resources to `404`; business-rule,
  lifecycle, concurrency, and translated constraint failures to `409` with `ruleId`; and unhandled errors to a
  generic `500` (`src/Tms.Api/Middleware/TmsExceptionHandler.cs:36-123`).
- Transport order creation/update, tracking-event creation, and settlement creation declare validation responses;
  lifecycle and missing-resource responses are declared at the relevant controller actions. The frontend interceptor
  parses failures as `ApiError`; it globally toasts network/5xx failures and leaves 4xx presentation to the feature
  (`frontend/src/app/core/errors/error.interceptor.ts:7-24`).
- Reservation overlap and settlement unique-constraint errors have translations in `PersistenceGuard`. A repeated
  settlement request returns `409`, `SINGLE_SETTLEMENT` (service check; the unique index added by
  `MakeSettlementTransportOrderIdUnique` covers racing writes). A concurrent vehicle update is mapped to
  the overlap business rule (`src/Tms.Core/Services/PersistenceGuard.cs:20-59`,
  `src/Tms.Core/Services/SettlementService.cs:45-62`,
  `src/Tms.Infrastructure/Migrations/20261206174034_MakeSettlementTransportOrderIdUnique.cs`; see
  [DEF-001](../analysis/suspected-defects.md#def-001-settlement-uniqueness-not-enforced-by-initial-migration)).

## Persistence boundary

`ITmsDbContext` exposes EF query types (`DbSet<T>`), `SaveChangesAsync`, and `BeginTransactionAsync`, not a separate
repository (`src/Tms.Core/Interfaces/ITmsDbContext.cs:8-32`). `TmsDbContext` maps those sets and applies
configurations from its assembly; its conventions store/read `DateTime` values as UTC
(`src/Tms.Infrastructure/Persistence/TmsDbContext.cs:8-37`). The initial migration creates the workflow tables,
including `TransportOrders`, `VehicleReservations`, `Shipments`, `TrackingEvents`, `Settlements`,
`AdditionalCharges`, `FreightRates`, and `Vehicles`
(`src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:15-198`). SQLite triggers guard active
reservation overlap (`src/Tms.Infrastructure/Persistence/ReservationOverlapTriggerSql.cs:5-42`).

## Events and integrations observed in these paths

`TrackingEvent` is an application entity persisted for shipment tracking, with event type, location, description and
timestamp fields (`src/Tms.Core/Models/TrackingEvent.cs:5-20`). Shipment start and delivery create
`ShipmentStarted` and `ShipmentDelivered` tracking records; users may add a restricted set of manual tracking event
types (`src/Tms.Core/Services/ShipmentService.cs:18-22`, `67-128`, `131-181`, `184-241`).
These are stored workflow records, not evidence of an outbound domain-event bus. In the inspected API startup,
service registrations, and workflow methods cited above, writes go through `ITmsDbContext` and structured
`ILogger` calls; no publish/outbox/webhook call is shown (`src/Tms.Api/Program.cs:8-40`,
`src/Tms.Api/Configuration/PersistenceConfiguration.cs:33-41`,
`src/Tms.Core/Services/TransportOrderService.cs:45-151`,
`src/Tms.Core/Services/ShipmentService.cs:67-241`,
`src/Tms.Core/Services/SettlementService.cs:36-87`). This is a bounded observation about those inspected code
paths, not a claim about code outside that scope.
