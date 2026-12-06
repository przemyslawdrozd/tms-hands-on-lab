# System Overview — Phase 1 Shared Core

> This document describes the system **as implemented**; where it disagrees with other docs, the code wins.
> Related documents:
> [data model](data-model.md) · [API overview](api-overview.md) · [business rules](../domain/business-rules.md) ·
> [transport lifecycle](../domain/transport-lifecycle.md) · [ADRs](../decisions/README.md) ·
> [getting started](../getting-started.md).

> ⚠️ **This system is for training only.** It runs on `localhost`, has **no authentication or authorization**,
> and contains **only synthetic data**. Do not deploy it, expose it on a network, or store real data in it.

## 1. Purpose

This is a deliberately simplified road **Transportation Management System (TMS)**. It is the neutral starting
point (the "shared core") for GitHub Copilot CLI and agentic development workshops. It covers five business areas:

- Transport Orders
- Fleet Management
- Shipment Tracking
- Delay Alerts (BR-011)
- Freight Settlement
- Dashboard

## 2. System architecture

```mermaid
flowchart LR
    user([Workshop participant])
    subgraph Browser
        spa[Angular 22 SPA<br/>standalone components]
    end
    subgraph DevServer["Angular dev server — ng serve<br/>http://localhost:4200"]
        static[Static assets / JS bundles]
        proxy[Dev proxy<br/>proxy.conf.json<br/>/api, /health]
    end
    subgraph Api["ASP.NET Core API — Kestrel<br/>http://localhost:5080"]
        mw[Exception handler → ProblemDetails<br/>Status code pages, CORS dev policy]
        ctrl[Controllers /api/*]
        svc[Business services<br/>Tms.Core]
        ef[TmsDbContext<br/>EF Core 10]
        health["/health"]
        oas["/openapi/v1.json<br/>Development only"]
    end
    db[(SQLite file<br/>src/Tms.Api/App_Data/tms-lab.db)]

    user --> spa
    spa -- "GET pages/bundles" --> static
    spa -- "HTTP JSON (same origin)" --> proxy
    proxy -- "forward /api, /health" --> mw
    mw --> ctrl --> svc --> ef --> db
    mw --> health --> ef
    mw --> oas
```

- **Relative API URLs.** The SPA calls the API with relative URLs (`environment.apiBaseUrl = ''`). During
  development, the Angular dev server proxies `/api` and `/health` to `http://localhost:5080`, so the browser only
  ever talks to `http://localhost:4200`.
- **CORS for direct calls.** The API also registers a CORS policy that allows `http://localhost:4200`
  (Development only), for calls that bypass the proxy.
- **One process, one SQLite file.** The API migrates and seeds the database at start-up, controlled by
  `Database:InitializeOnStartup` and `Database:Seed`. Both default to `true`.

## 3. Projects and dependencies

```mermaid
flowchart TB
    api[Tms.Api<br/>ASP.NET Core Web API<br/>net10.0]
    infra[Tms.Infrastructure<br/>EF Core SQLite, migrations, seeder<br/>net10.0]
    core[Tms.Core<br/>entities, enums, DTOs, exceptions,<br/>services, ITmsDbContext<br/>net10.0]
    ut[tests/Tms.UnitTests<br/>xUnit + SQLite]
    it[tests/Tms.IntegrationTests<br/>xUnit + WebApplicationFactory]
    fe[frontend<br/>Angular 22 SPA]
    seed[(database/seed-data/*.json<br/>embedded resources)]

    api --> infra
    api --> core
    infra --> core
    infra -. embeds .-> seed
    ut --> core
    ut --> infra
    it --> api
    it --> infra
    it --> core
    fe -. HTTP .-> api
```

| Project | Responsibility | Key packages |
|---|---|---|
| `src/Tms.Core` | Entities with lifecycle methods, enums, DTOs, exceptions, business services, `ITmsDbContext`, `BusinessRuleIds` | `Microsoft.EntityFrameworkCore` 10.0.15 (no provider) |
| `src/Tms.Infrastructure` | `TmsDbContext`, entity configurations, the `InitialCreate` migration (including the BR-003 triggers), UTC converters, the connection-string resolver, the seeder | `Microsoft.EntityFrameworkCore.Sqlite` 10.0.15 |
| `src/Tms.Api` | Controllers, `TmsExceptionHandler`, DI composition, OpenAPI, the health check, CORS, `--init-db` mode | `Microsoft.AspNetCore.OpenApi` 10.0.15, `Microsoft.EntityFrameworkCore.Design` 10.0.15 |
| `tests/Tms.UnitTests` | Business-rule tests against the services | xUnit 2.9.3, EF Core SQLite |
| `tests/Tms.IntegrationTests` | HTTP-level tests via `WebApplicationFactory<Program>` | `Microsoft.AspNetCore.Mvc.Testing` 10.0.15 |
| `frontend` | Angular SPA (5 features), Vitest unit tests | Angular 22.3, TypeScript 6.0, RxJS 7.8 |

**Dependency direction.** `Api → Infrastructure → Core`, plus `Api → Core`.

- `Tms.Core` does not reference `Tms.Infrastructure`.
- `Tms.Core` uses EF Core only through the `ITmsDbContext` abstraction (see
  [ADR-0006](../decisions/0006-ef-dbcontext-without-repositories.md)).
- There is no repository layer.

## 4. Main components

```mermaid
flowchart LR
    subgraph Angular["frontend/src/app"]
        direction TB
        shell[layout/Shell<br/>header, sidebar, toasts]
        f_dash[features/dashboard]
        f_orders[features/transport-orders<br/>list, form, details]
        f_fleet[features/fleet<br/>list, availability, form, details]
        f_track[features/tracking<br/>shipment list, details]
        f_settle[features/settlements<br/>list, details, form, preview]
        s_api[core/api<br/>TransportOrdersService, VehiclesService,<br/>ShipmentsService, SettlementsService,<br/>DashboardService]
        s_err[core/errors<br/>errorInterceptor, ApiError]
        s_notif[core/notifications<br/>NotificationService]
        shell --> f_dash & f_orders & f_fleet & f_track & f_settle
        f_dash & f_orders & f_fleet & f_track & f_settle --> s_api
        s_api --> s_err --> s_notif
    end

    subgraph Controllers["Tms.Api/Controllers"]
        c_to[TransportOrdersController<br/>/api/transport-orders]
        c_v[VehiclesController<br/>/api/vehicles]
        c_s[ShipmentsController<br/>/api/shipments]
        c_st[SettlementsController<br/>/api/settlements]
        c_d[DashboardController<br/>/api/dashboard]
    end

    subgraph Services["Tms.Core/Services"]
        tos[TransportOrderService]
        vas[VehicleAssignmentService]
        vs[VehicleService]
        ss[ShipmentService<br/>tracking, delay alerts (BR-011)]
        sts[SettlementService]
        ds[DashboardService]
        pg[PersistenceGuard]
    end

    dbc[TmsDbContext : ITmsDbContext]
    sqlite[(SQLite)]

    s_api -- HTTP --> Controllers
    c_to --> tos & vas & ss & sts
    c_v --> vs & vas
    c_s --> ss
    c_st --> sts
    c_d --> ds
    tos & vas & vs & ss & sts --> pg
    pg --> dbc
    ds --> dbc
    tos & vas & vs & ss & sts --> dbc
    dbc --> sqlite
```

### Backend services

| Service | Responsibilities | Rules |
|---|---|---|
| `TransportOrderService` | List/get orders; create (generates `TO-{year}-{nnnn}`); update (Draft only); approve; cancel (releases the reservation) | BR-005, BR-008, BR-009, LIFECYCLE |
| `VehicleAssignmentService` | Assign a vehicle (transaction plus reservation); search for available vehicles | BR-001, BR-002, BR-003, BR-008, BR-009, BR-010 |
| `VehicleService` | List/get/create/update vehicles; reservation history | BR-002, BR-009, BR-010, LIFECYCLE |
| `ShipmentService` | Start a shipment, add tracking events, create delay alerts, deliver | BR-003, BR-004, BR-010, BR-011, LIFECYCLE |
| `SettlementService` | Create a settlement (cost calculation); list/get | BR-006, BR-007, BR-009 |
| `DashboardService` | Summary counters, total costs, the 5 most recent orders | – |
| `PersistenceGuard` | Runs `SaveChanges` plus commit, and translates database errors: `DbUpdateConcurrencyException` → BR-003; trigger abort → BR-003; unique violation on `Settlements.TransportOrderId` → BR-007 | BR-003, BR-007 |

Transport order status transitions are methods on the `TransportOrder` entity:

- `UpdateDetails`
- `Approve`
- `AssignVehicle`
- `StartShipment`
- `MarkDelivered`
- `MarkSettled`
- `Cancel`

There is no "set status" API. Every service gets a `TimeProvider` injected, so the current UTC time is testable.

### Frontend

- **Technology.**
  - Angular 22 **standalone** components and signals.
  - Lazy-loaded feature routes and Reactive Forms.
  - `HttpClient` with `withFetch()` and a functional `errorInterceptor`.
  - No NgRx and no Angular Material; the styling is an in-house SCSS UI kit in `shared/styles`.
- **Routes.**
  - `/dashboard`
  - `/transport-orders`, plus `/new`, `/:id`, `/:id/edit` and `/:id/settle`
  - `/fleet`, plus `/new`, `/:id` and `/:id/edit`. The availability search is embedded in the list page.
  - `/tracking`, plus `/:id`
  - `/settlements`, plus `/:id`
  - Unknown paths show a not-found page.
- **Error handling.** `errorInterceptor` converts every HTTP failure into an `ApiError` with title, detail,
  `ruleId`, field `errors` and `traceId`.
  - Network errors (status 0) and 5xx errors raise a global toast.
  - 4xx errors are shown by the feature that made the call.
- **Settlement preview.** The settlement form shows a client-side cost preview that uses the same rounding
  formula as the backend. The backend result is authoritative.

## 5. Data flow — assign a vehicle

This is what happens for `POST /api/transport-orders/15/assign-vehicle` with `{ "vehicleId": 3 }` (seed order
`TO-2026-0015`, 3 500 kg, and vehicle `PO 203KC`, 6 000 kg):

```mermaid
sequenceDiagram
    autonumber
    actor U as Dispatcher (browser)
    participant FE as Angular OrderDetails
    participant PX as Dev proxy :4200
    participant C as TransportOrdersController
    participant S as VehicleAssignmentService
    participant DB as TmsDbContext / SQLite
    participant EH as TmsExceptionHandler

    U->>FE: Click "Assign" on an available vehicle
    FE->>PX: POST /api/transport-orders/15/assign-vehicle {vehicleId: 3}
    PX->>C: forward to http://localhost:5080
    C->>S: AssignVehicleAsync(15, request)
    S->>S: vehicleId > 0 ? else 400
    S->>DB: BEGIN TRANSACTION
    S->>DB: load order (+vehicle, shipment, settlement) and vehicle (Version = n)
    alt order or vehicle missing
        S-->>EH: NotFoundException → 404
    end
    S->>S: BR-001 order.Status == Approved
    S->>S: BR-010 vehicle not Maintenance/OutOfService
    S->>S: BR-002 CargoWeightKg ≤ MaxCapacityKg
    S->>DB: BR-003 query Active reservations overlapping [pickup, delivery)
    alt any rule violated
        S-->>EH: BusinessRuleViolationException(ruleId) → 409
    end
    S->>S: order.AssignVehicle() → Assigned
    S->>DB: INSERT VehicleReservation (Active, [pickup, delivery))
    Note over DB: BEFORE INSERT trigger aborts with "BR-003: ..." if an overlapping Active reservation exists
    S->>DB: UPDATE Vehicles SET Status='Reserved' (if Available), Version=n+1 WHERE Id=3 AND Version=n
    Note over DB: 0 rows affected (concurrent change) → DbUpdateConcurrencyException
    S->>DB: COMMIT (PersistenceGuard.SaveAndCommitAsync)
    alt trigger abort or concurrency conflict
        S-->>EH: translated to BusinessRuleViolationException BR-003 → 409, transaction rolled back
    end
    S-->>C: TransportOrderDto (status Assigned)
    C-->>FE: 200 OK
    FE-->>U: Toast "Vehicle assigned", details reloaded
```

BR-003 is enforced in three layers (see [ADR-0007](../decisions/0007-reservation-concurrency-strategy.md)):

1. the service-level overlap query;
2. the `Vehicle.Version` optimistic concurrency token;
3. the SQLite `BEFORE INSERT` and `BEFORE UPDATE` triggers on `VehicleReservations`.

## 6. Transport order lifecycle (compact)

For the full description, side effects and forbidden transitions, see
[transport-lifecycle.md](../domain/transport-lifecycle.md).

```mermaid
stateDiagram-v2
    [*] --> Draft: POST /api/transport-orders
    Draft --> Draft: PUT (edit)
    Draft --> Approved: approve
    Approved --> Assigned: assign-vehicle (BR-001/002/003/010)
    Assigned --> InTransit: start-shipment (BR-004/010/003)
    InTransit --> Delivered: deliver shipment
    Delivered --> Settled: settlement (BR-006/007/009)
    Draft --> Cancelled: cancel
    Approved --> Cancelled: cancel
    Assigned --> Cancelled: cancel (reservation Released)
    Settled --> [*]
    Cancelled --> [*]
```

## 7. Cross-cutting concerns

**Errors**

- Services throw four exception types:
  - `RequestValidationException` → 400
  - `NotFoundException` → 404
  - `BusinessRuleViolationException` → 409
  - `InvalidStatusTransitionException` → 409
- `TmsExceptionHandler` (an `IExceptionHandler`) maps them to RFC 9457 Problem Details
  (`application/problem+json`). Each response includes `traceId`, `instance` and an optional `ruleId`
  (`BR-001`…`BR-010` or `LIFECYCLE`). BR-011 defines delay-alert behavior; successful replays do not return a `ruleId`.
- Unhandled exceptions return 500 with a generic detail. The exception itself is only logged.
- `UseStatusCodePages()` turns error statuses that have no body (for example a 404 for an unknown route) into
  Problem Details.
- Details: [api-overview.md](api-overview.md#7-errors--problem-details).

**Validation**

- Validation is hand-written in the services, using the `ValidationErrors` helper. It covers:
  - required fields
  - max lengths
  - positive numbers (BR-009)
  - date order (BR-008)
- All field errors are collected and returned together.
- Malformed JSON and wrong types are rejected earlier by `[ApiController]` model binding. The result is a 400
  `ValidationProblemDetails` without a `ruleId`.
- There is no FluentValidation and no DataAnnotations.

**Logging**

- Default ASP.NET Core console logging. `Microsoft.AspNetCore` and EF Core SQL command logs are set to `Warning`.
- Every state change is logged with structured `LogInformation`: order created/approved/cancelled, vehicle
  assigned, shipment started/delivered, settlement created.
- `LogWarning` for validation and rule violations; `LogError` for unhandled exceptions.

**Transactions**

- Multi-entity operations run in an explicit `BeginTransactionAsync`, then `SaveChanges`, then commit.
- These operations are: create order, assign, cancel, start shipment, add a delay event and its alert, deliver, settle, and vehicle update.

**Concurrency**

- `Vehicle.Version` is the concurrency token. `Vehicle.Touch()` increments it on every vehicle change.
- Database triggers prevent overlapping reservations.
- A unique index enforces BR-007.
- All conflicts return 409.

**Time**

- All timestamps are UTC, and `TimeProvider` is injected into the services.
- Incoming dates are normalised: `Unspecified` is treated as UTC, and `Local` is converted.
- EF value converters mark values read from SQLite as UTC.

**JSON**

- `System.Text.Json` with camelCase property names.
- Enums are serialized as strings (`JsonStringEnumConverter`).
- Dates use ISO-8601.

**OpenAPI**

- The `Microsoft.AspNetCore.OpenApi` document is served at `GET /openapi/v1.json`, in the **Development
  environment only**.
- No Swagger UI is bundled. Use `src/Tms.Api/Tms.Api.http` or any OpenAPI viewer.

**Health**

- `GET /health` runs a `database` check (`CanConnectAsync`).
- It returns 200 for Healthy/Degraded and 503 for Unhealthy.
- JSON body: `{ status, checks: [{ name, status, description }] }`.

**CORS**

- The `AngularDevServer` policy allows `http://localhost:4200` with any header and method.
- It is enabled in Development only, and is normally unused because of the dev proxy.

**Configuration**

`appsettings.json` sets:

- `Urls = http://localhost:5080`
- `ConnectionStrings:Tms = Data Source=App_Data/tms-lab.db`. The relative path is resolved against the API
  content root, and the directory is created automatically.
- `Database:InitializeOnStartup` and `Database:Seed`

The `http` profile in `launchSettings.json` sets `ASPNETCORE_ENVIRONMENT=Development`.

**Database initialisation**

- On start-up the API runs `Database.MigrateAsync()` followed by an idempotent seed.
- `dotnet run --project src/Tms.Api -- --init-db` migrates, seeds and then exits. It is used by
  `scripts/setup.ps1` and `scripts/reset-database.ps1`.

## 8. Deliberate simplifications

These simplifications are intentional for the shared baseline (see
[ADR-0003](../decisions/0003-simple-monolith-shared-core.md) and
[ADR-0004](../decisions/0004-defer-ddd-and-cqrs.md)). They are candidates for later workshop phases.

- A simple layered monolith: no DDD aggregates or domain events, no CQRS/MediatR, no event bus or outbox, and no
  microservices.
- Services use `ITmsDbContext` directly. There are no repositories and no unit-of-work wrapper.
- Validation and mapping (`DtoMapper`) are hand-written. There is no FluentValidation or AutoMapper.
- There is no authentication, authorization, user or role model, and no audit trail.
- List endpoints have no paging, sorting or search parameters; the only filter is `status`.
- There are no delete endpoints. Customers, carriers, drivers and stops are plain strings on the order.
- There is a single currency (`PLN`), with no taxes or invoices. Freight rates exist per vehicle type only.
- SQLite limitations are accepted:
  - Decimals are stored as `TEXT`, so decimal sums and comparisons are done in memory.
  - There is a single writer.
- There is no production hosting configuration (HTTPS, reverse proxy, Docker, cloud). The frontend is served only
  by `ng serve`.

## 9. Security notice

The application is **training material for localhost use only**:

- Kestrel listens on `http://localhost:5080` (HTTP only, loopback). The dev server listens on
  `http://localhost:4200`.
- There is **no authentication**. Anyone who can reach these ports can read and change all data.
- All customers, vehicles and orders in the seed data are **synthetic**.
- Do not expose the ports or deploy the app, and do not enter personal or real business data.
