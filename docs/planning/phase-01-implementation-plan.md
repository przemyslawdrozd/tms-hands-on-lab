# Phase 1 — Shared Core: Implementation Plan

> Status legend: ☐ pending · ◐ in progress · ☑ done (verified) · ⚠ done with limitations
>
> This document is the **binding contract** for everyone working on Phase 1 (humans and agents).
> Change it deliberately and keep it in sync with the code.

## 1. Workspace & environment (verified 2026-12-04)

| Item | Value |
|---|---|
| OS | Windows 11 Pro x64, PowerShell 7.x |
| .NET SDK | 10.0.404 (pinned in `global.json`, `rollForward: latestFeature`) |
| ASP.NET Core / EF Core runtime | 10.0.15 |
| dotnet-ef | 10.0.15 (local tool manifest `.config/dotnet-tools.json`) |
| Node.js / npm | 24.18.0 / 11.16.0 (nvm-windows) |
| Angular CLI / framework | 22.3.x (project-local, no global `ng`) |
| TypeScript | ~6.0.x (Angular 22 requires `>=6.0 <6.1`) |
| Test runners | xUnit 2.9.3 (.NET), Vitest (Angular default runner) |
| SQLite CLI | 3.54.1 (optional, for inspection only) |

Phase 0 (`docs/planning/phase-00-environment-report.md`) left `README.md`, `global.json`, `.gitignore`,
`.editorconfig`, `scripts/check-prerequisites.ps1`, `scripts/setup-environment.ps1` and docs under `docs/development/`.
These are extended, not overwritten blindly.

## 2. Scope

In scope: everything in the Phase 1 brief — shared monolith (API + Angular + SQLite), BR-001…BR-010,
seed data, tests, docs, Windows scripts. Out of scope: auth, DDD/CQRS/MediatR, modular monolith,
event bus/outbox/inbox, Docker, cloud, Copilot customization (agents, skills, hooks, instructions),
Greenfield/Legacy branches.

## 3. Solution structure

```text
Tms.slnx
src/Tms.Core            entities, enums, DTOs, exceptions, business services, ITmsDbContext
src/Tms.Infrastructure  TmsDbContext, entity configurations, migrations, seeder (+ embedded seed JSON)
src/Tms.Api             controllers, ProblemDetails middleware, OpenAPI, health, DI composition
tests/Tms.UnitTests     business-rule tests (services + SQLite in-memory connection)
tests/Tms.IntegrationTests  WebApplicationFactory + isolated temp SQLite file
frontend/               Angular 22 standalone app (no Angular Material — small custom UI kit)
database/seed-data/     deterministic seed JSON (embedded into Tms.Infrastructure)
scripts/                PowerShell developer scripts
docs/, labs/            documentation
```

Deliberate deviations from the brief's tree (justified, no empty abstractions):

- **No `Repositories/` folder.** Services use `ITmsDbContext` (DbSets + `SaveChangesAsync` + transaction helper).
  A generic repository on top of EF Core would be an empty abstraction. `Tms.Core` therefore references
  `Microsoft.EntityFrameworkCore` (abstractions only, no provider).
- **`.slnx`** solution format (SDK 10 default).
- `Tms.Api/Configuration/` holds DI / options / OpenAPI setup extension methods.

Dependency direction: `Api → Infrastructure → Core`; `Api → Core`.

## 4. Domain model (persistence)

All ids are `int` identity. All timestamps are **UTC `DateTime`**. Enums are stored **as strings**
(`HasConversion<string>()`) and serialized as strings in JSON (`JsonStringEnumConverter`). Money is `decimal`.
`TimeProvider` is injected for "now" (testable).

| Entity | Fields |
|---|---|
| `TransportOrder` | Id, OrderNumber (unique, e.g. `TO-2026-0001`), CustomerName, Origin, Destination, CargoDescription, CargoWeightKg (decimal), DistanceKm (decimal), PlannedPickupDate, PlannedDeliveryDate, AssignedVehicleId?, Status, CancellationReason?, CreatedAt, UpdatedAt |
| `Vehicle` | Id, RegistrationNumber (unique), Manufacturer, Model, VehicleType, MaxCapacityKg (decimal), Status, Version (int, **concurrency token**), CreatedAt, UpdatedAt |
| `VehicleReservation` | Id, VehicleId, TransportOrderId, StartsAt, EndsAt, Status (`Active/Released/Completed`), CreatedAt, ReleasedAt? |
| `Shipment` | Id, TransportOrderId (unique), VehicleId, Status (`InTransit/Delivered`), StartedAt, DeliveredAt? |
| `TrackingEvent` | Id, ShipmentId, EventType, Location, Description, Timestamp |
| `Settlement` | Id, TransportOrderId (**unique index — BR-007**), DistanceKm, RatePerKm, BaseCost, AdditionalChargesTotal, TotalCost, Currency (`PLN`), CreatedAt |
| `AdditionalCharge` | Id, SettlementId, Description, Amount |
| `FreightRate` | Id, VehicleType (unique), RatePerKm, Currency |

Enums:

- `TransportOrderStatus`: Draft, Approved, Assigned, InTransit, Delivered, Settled, Cancelled
- `VehicleStatus`: Available, Reserved, InTransit, Maintenance, OutOfService
- `VehicleType`: Van, LightTruck, HeavyTruck, Refrigerated
- `ReservationStatus`: Active, Released, Completed
- `ShipmentStatus`: InTransit, Delivered
- `TrackingEventType`: ShipmentStarted, VehicleDeparted, LocationUpdated, ShipmentDelayed, ShipmentDelivered

Concepts `Cargo` and `TransportStop` are represented by the order's cargo fields and Origin/Destination
(documented in the ubiquitous language). Customers are synthetic names on the order (no Customer entity).

## 5. Lifecycle & business rules

Lifecycle transitions are methods on `TransportOrder` (e.g. `Approve()`, `AssignVehicle(...)`, `StartShipment()`,
`MarkDelivered()`, `MarkSettled()`, `Cancel(reason)`); any other transition throws `InvalidStatusTransitionException`.
There is no "set status" API.

| From | Operation | To |
|---|---|---|
| Draft | Approve | Approved |
| Approved | Assign vehicle | Assigned |
| Assigned | Start shipment | InTransit |
| InTransit | Deliver shipment | Delivered |
| Delivered | Create settlement | Settled |
| Draft / Approved / Assigned | Cancel | Cancelled |

Side effects:

- **Assign**: in one transaction — create `Active` reservation `[PlannedPickupDate, PlannedDeliveryDate)`,
  order → Assigned, vehicle → Reserved (if Available), `Vehicle.Version++`.
- **Start shipment**: create `Shipment` + `ShipmentStarted` event, order → InTransit, vehicle → InTransit.
- **Deliver**: `ShipmentDelivered` event, shipment → Delivered, order → Delivered, reservation → Completed,
  vehicle → Available (or Reserved if it still has other active reservations).
- **Cancel** (Draft/Approved/Assigned): order → Cancelled; active reservation → Released (BR-005);
  vehicle → Available if no other active reservations remain.
- **Settlement**: order → Settled, settlement + charges stored atomically.
- **Edit (PUT)**: only in Draft.

| Rule | Description | Enforcement | HTTP |
|---|---|---|---|
| BR-001 | Vehicle can be assigned only to an **Approved** order | `TransportOrder.AssignVehicle` | 409 |
| BR-002 | Cargo weight ≤ vehicle MaxCapacityKg (also on vehicle capacity update with active reservations) | assignment service | 409 |
| BR-003 | No two **Active** reservations of a vehicle may overlap; half-open intervals `[start,end)` — touching boundaries do not collide. Concurrency: check inside transaction **plus** `Vehicle.Version` optimistic concurrency token (concurrent assigners → one gets `DbUpdateConcurrencyException` → 409) **plus** SQLite `BEFORE INSERT` trigger on `VehicleReservations` aborting overlapping active inserts (DB-level guarantee) | service + DB | 409 |
| BR-004 | Shipment can start only when order is Assigned and has an assigned vehicle | `TransportOrder.StartShipment` | 409 |
| BR-005 | InTransit/Delivered/Settled (and Cancelled) orders cannot be cancelled; cancellation before start releases the reservation | `TransportOrder.Cancel` + service | 409 |
| BR-006 | Settlement only for Delivered orders | settlement service | 409 |
| BR-007 | One settlement per order; repeat → 409, never double-charged; **unique index** on `Settlements.TransportOrderId` (DbUpdateException mapped to 409) | service + DB | 409 |
| BR-008 | PlannedDeliveryDate > PlannedPickupDate | validation on create/update | 400 |
| BR-009 | CargoWeightKg, DistanceKm, MaxCapacityKg, RatePerKm (and charge amounts) > 0 | validation | 400 |
| BR-010 | Vehicles in Maintenance/OutOfService cannot be assigned (or used to start a shipment) | assignment service | 409 |

Money rounding: `Math.Round(x, 2, MidpointRounding.AwayFromZero)`.
`BaseCost = round(DistanceKm × RatePerKm)`, each charge amount rounded to 2 dp,
`TotalCost = BaseCost + Σ charges`. Currency is always `PLN`. `RatePerKm` comes from the request or,
if omitted, from `FreightRate` for the assigned vehicle's type.
Note: EF Core SQLite cannot `SUM`/`ORDER BY` decimals server-side — aggregate decimals in memory.

Vehicle manual updates (`PUT`): status may be set only to Available / Maintenance / OutOfService; rejected (409)
when the vehicle is InTransit or has active reservations and the change would make them invalid
(→ Maintenance/OutOfService, or capacity below a reserved cargo weight). Reserved/InTransit are system-managed.

## 6. REST API contract (JSON, camelCase, enums as strings, dates ISO-8601 UTC)

Base URL (dev): `http://localhost:5080`. OpenAPI document: `GET /openapi/v1.json` (Development only).
HTTP request samples: `src/Tms.Api/Tms.Api.http`.

### DTOs

```ts
TransportOrderDto { id; orderNumber; customerName; origin; destination; cargoDescription; cargoWeightKg; distanceKm;
  plannedPickupDate; plannedDeliveryDate; assignedVehicleId: number|null; assignedVehicleRegistration: string|null;
  status; cancellationReason: string|null; shipmentId: number|null; settlementId: number|null; createdAt; updatedAt }
SaveTransportOrderRequest { customerName; origin; destination; cargoDescription; cargoWeightKg; distanceKm;
  plannedPickupDate; plannedDeliveryDate }                                   // POST and PUT
AssignVehicleRequest { vehicleId }
CancelTransportOrderRequest { reason?: string }

VehicleDto { id; registrationNumber; manufacturer; model; vehicleType; maxCapacityKg; status; createdAt; updatedAt }
CreateVehicleRequest { registrationNumber; manufacturer; model; vehicleType; maxCapacityKg }   // status = Available
UpdateVehicleRequest { registrationNumber; manufacturer; model; vehicleType; maxCapacityKg; status }
VehicleReservationDto { id; vehicleId; transportOrderId; orderNumber; startsAt; endsAt; status; createdAt; releasedAt: string|null }

ShipmentDto { id; transportOrderId; orderNumber; customerName; vehicleId; vehicleRegistration; origin; destination;
  status; startedAt; deliveredAt: string|null; lastEventType: string|null; lastEventAt: string|null }
TrackingEventDto { id; shipmentId; eventType; location; description; timestamp }
AddTrackingEventRequest { eventType: 'VehicleDeparted'|'LocationUpdated'|'ShipmentDelayed'; location; description; timestamp?: string }
DeliverShipmentRequest { location?: string; description?: string }

SettlementDto { id; transportOrderId; orderNumber; customerName; distanceKm; ratePerKm; baseCost; additionalChargesTotal;
  totalCost; currency; createdAt; additionalCharges: AdditionalChargeDto[] }
AdditionalChargeDto { id; description; amount }
CreateSettlementRequest { ratePerKm?: number; additionalCharges: { description; amount }[] }

DashboardSummaryDto { totalTransportOrders; draftOrders; approvedOrders; activeShipments; deliveredShipments;
  availableVehicles; totalTransportCosts; currency; recentTransportOrders: TransportOrderDto[] }   // 5 most recent
```

`deliveredShipments` = shipments with status Delivered (includes settled orders).
`availableVehicles` = vehicles with status Available. `totalTransportCosts` = Σ settlement TotalCost.

### Endpoints

| Method | Path | Body | Success |
|---|---|---|---|
| GET | `/api/transport-orders?status={status}` | – | 200 `TransportOrderDto[]` (newest first) |
| GET | `/api/transport-orders/{id}` | – | 200 |
| POST | `/api/transport-orders` | SaveTransportOrderRequest | 201 + Location (status Draft) |
| PUT | `/api/transport-orders/{id}` | SaveTransportOrderRequest | 200 (Draft only, else 409) |
| POST | `/api/transport-orders/{id}/approve` | – | 200 `TransportOrderDto` |
| POST | `/api/transport-orders/{id}/assign-vehicle` | AssignVehicleRequest | 200 `TransportOrderDto` |
| POST | `/api/transport-orders/{id}/cancel` | CancelTransportOrderRequest (optional) | 200 `TransportOrderDto` |
| POST | `/api/transport-orders/{id}/start-shipment` | – | 201 `ShipmentDto` |
| POST | `/api/transport-orders/{id}/settlement` | CreateSettlementRequest | 201 `SettlementDto` |
| GET | `/api/vehicles?status={status}` | – | 200 `VehicleDto[]` |
| GET | `/api/vehicles/{id}` | – | 200 |
| POST | `/api/vehicles` | CreateVehicleRequest | 201 + Location |
| PUT | `/api/vehicles/{id}` | UpdateVehicleRequest | 200 |
| GET | `/api/vehicles/available?transportOrderId=` **or** `?from=&to=&minCapacityKg=` | – | 200 `VehicleDto[]` (400 if neither / from ≥ to) |
| GET | `/api/vehicles/{id}/reservations` | – | 200 `VehicleReservationDto[]` (newest first) |
| GET | `/api/shipments?status={status}` | – | 200 `ShipmentDto[]` |
| GET | `/api/shipments/{id}` | – | 200 |
| POST | `/api/shipments/{id}/events` | AddTrackingEventRequest | 201 `TrackingEventDto` (409 if not InTransit; 400 for system event types) |
| GET | `/api/shipments/{id}/events` | – | 200 `TrackingEventDto[]` (chronological) |
| POST | `/api/shipments/{id}/deliver` | DeliverShipmentRequest (optional) | 200 `ShipmentDto` |
| GET | `/api/settlements` | – | 200 `SettlementDto[]` |
| GET | `/api/settlements/{id}` | – | 200 |
| GET | `/api/dashboard/summary` | – | 200 `DashboardSummaryDto` |
| GET | `/health` | – | 200 `{ "status": "Healthy" }` (includes DB connectivity) |

### Errors — RFC 9457 Problem Details (`application/problem+json`)

`{ type, title, status, detail, instance, traceId, ruleId?, errors? }`

- 400 — input validation (`ValidationProblemDetails` with `errors`), BR-008/BR-009 carry `ruleId`.
- 404 — entity not found.
- 409 — business rule / lifecycle violation (`ruleId` = `BR-00x` or `LIFECYCLE`), concurrency conflict (`BR-003`), unique violation (`BR-007`).
- 500 — unhandled; generic detail, full exception only in logs.

Exceptions (in `Tms.Core/Exceptions`): `NotFoundException`, `BusinessRuleViolationException(ruleId, message)`,
`InvalidStatusTransitionException` (ruleId `LIFECYCLE`), `RequestValidationException(ruleId, errors)`.
Mapped centrally by `Tms.Api/Middleware` (`IExceptionHandler`).

## 7. Database, seeding, configuration

- Connection string `ConnectionStrings:Tms` = `Data Source=App_Data/tms-lab.db`; a relative path is resolved
  against the API content root → **`src/Tms.Api/App_Data/tms-lab.db`** (git-ignored, the only file reset scripts may delete,
  together with its `-wal`/`-shm`/`-journal` siblings).
- On startup (setting `Database:InitializeOnStartup`, default `true`): `Database.Migrate()` then idempotent seed.
- `dotnet run --project src/Tms.Api -- --init-db` → migrate + seed, then exit (used by scripts).
- Seeder: data in `database/seed-data/*.json`, embedded as resources into `Tms.Infrastructure`. Fixed ids, fixed UTC dates.
  Idempotent: skipped if any vehicle/order already exists; runs in one transaction.
- Initial migration name: `InitialCreate` (in `src/Tms.Infrastructure/Migrations`), including the BR-003 trigger SQL.
- Kestrel: `http://localhost:5080` only (launchSettings + appsettings). CORS for `http://localhost:4200` in Development
  (the Angular dev server also proxies `/api` and `/health`).

Seed content (synthetic only):

- 12 vehicles: 5 InTransit, 2 Reserved, 1 Maintenance, 1 OutOfService, 3 Available (incl. a small van ≈1 200 kg to demo BR-002 and a 24 000 kg heavy truck).
- 20 orders: 3 Draft, 3 Approved (one with cargo exceeding small vehicles), 2 Assigned, 5 InTransit, 2 Delivered, 3 Settled, 2 Cancelled.
- 5 fictional customers, cities: Wrocław, Warszawa, Poznań, Kraków, Gdańsk, Łódź, Katowice.
- Reservations consistent with statuses (Active for Assigned/InTransit, Completed for Delivered/Settled, Released for a cancelled one).
- 13 reservations (7 Active, 5 Completed, 1 Released).
- 10 shipments (5 InTransit, 5 Delivered), 32 tracking events, 3 settlements with additional charges
  (total 4 089.50 PLN), 4 freight rates.
- Planned (Draft/Approved/Assigned) dates in January 2027; active in early December 2026; completed in November 2026.

## 8. Frontend

- Angular 22 standalone components, lazy feature routes, `HttpClient` services per feature, typed interfaces,
  Reactive Forms with basic validation, notification service (toasts), loading & error states, no NgRx,
  no Angular Material (small in-house SCSS UI kit in `shared/`).
- `src/environments/environment*.ts` → `apiBaseUrl: ''`; `proxy.conf.json` proxies `/api` and `/health` to `http://localhost:5080`.
- Routes: `/dashboard`, `/transport-orders` (list+filter), `/transport-orders/new`, `/transport-orders/:id`,
  `/transport-orders/:id/edit`, `/fleet`, `/fleet/new`, `/fleet/:id`, `/fleet/:id/edit`, `/tracking`, `/tracking/:id`,
  `/settlements`, `/settlements/:id`, settlement form at `/transport-orders/:id/settle`.
- Tests (Vitest via `ng test`): component rendering, order form validation, service HTTP calls (`HttpTestingController`),
  error handling, status badge rendering.

## 9. Developer scripts (Windows PowerShell, PS 5.1 + 7 compatible)

`check-prerequisites.ps1` (existing), `setup.ps1` (tool restore, dotnet restore, npm ci, init DB),
`start-backend.ps1`, `start-frontend.ps1`, `run-tests.ps1` (backend + frontend, `-BackendOnly/-FrontendOnly`),
`reset-database.ps1` (requires `-Force` or typed confirmation; deletes only `src/Tms.Api/App_Data/tms-lab.db*`, then `--init-db`).

## 10. Work breakdown & status

| Step | Work | Status |
|---|---|---|
| 1 | Environment check, plan, solution + projects (`Tms.slnx`), Angular scaffold, package pins | ☑ |
| 2 | Domain model, enums, lifecycle, business rules | ☑ |
| 3 | EF Core DbContext, configurations, migration, seed | ☑ |
| 4 | Services, controllers, validation, ProblemDetails, OpenAPI, health | ☑ |
| 5 | Angular frontend (layout, routing, 5 features, API integration) | ☑ |
| 6 | Unit, integration, Angular tests; business workflow verification | ☑ |
| 7 | README, domain & architecture docs, ADRs, scripts | ☑ |
| 8 | Final validation & completion report | ☑ (see `phase-01-completion-report.md`) |

## 11. Implementation notes / contract refinements

The implementation refines the contract above in these places. The code is the source of truth; the detailed
rules are in [`business-rules.md`](../domain/business-rules.md) and [`api-overview.md`](../architecture/api-overview.md).

- **Vehicle `PUT /api/vehicles/{id}`** (`VehicleService.UpdateAsync`), checked after 404 and field validation:
  - requesting `Reserved` or `InTransit` (different from the current status) → **400**, field error on `status`, no `ruleId`;
  - changing the status to `Maintenance`/`OutOfService` while the vehicle is `Reserved`/`InTransit` or has an
    active reservation → **409 `BR-010`**;
  - any other status change of a `Reserved`/`InTransit` vehicle (e.g. back to `Available`) → **409 `LIFECYCLE`**;
  - `maxCapacityKg` below the cargo weight of an actively reserved order → **409 `BR-002`**.
- **Duplicate `registrationNumber`** (POST and PUT; compared after trim + upper-case) → **400** field error on
  `registrationNumber`, no `ruleId` (not 409).
- **Start shipment** additionally returns **409 `BR-003`** when the assigned vehicle is already used by another
  `InTransit` shipment (check order: 404 → BR-004 → BR-010 → BR-003).
- **`GET /api/vehicles/available`** excludes only `Maintenance`/`OutOfService` vehicles, vehicles with an
  overlapping `Active` reservation and vehicles below the minimum capacity. `Reserved`/`InTransit` vehicles **are
  included** when they have no overlapping reservation in the requested period. In `transportOrderId` mode the
  period is the order's planned pickup/delivery, the minimum capacity is the order's `cargoWeightKg`, and the
  order's own reservation is ignored.
- **Cancellation** keeps `AssignedVehicleId` on the cancelled order (history); only the reservation is released.
- **`GET /health`** returns `{ "status": "...", "checks": [ { "name", "status", "description" } ] }`, 200 for
  Healthy/Degraded and **503** when Unhealthy (database check `database`).
- **Settlement** (`POST /api/transport-orders/{id}/settlement`): the body is optional (empty body = rate from
  `FreightRate`, no charges). When no rate is given and no freight rate can be determined → **400 `BR-009`** on
  `ratePerKm`. **BR-007 is checked before BR-006**, so settling an already `Settled` order returns `BR-007`.
- **BR-003 trigger** exists for both **INSERT and UPDATE** (`BEFORE UPDATE OF Status, StartsAt, EndsAt, VehicleId`),
  not only INSERT.
- **`Vehicle.Version`** is incremented (`Vehicle.Touch`) on **every** vehicle change: assignment, shipment start,
  delivery, cancellation with a reservation, manual update. New vehicles start with `Version = 1`.
- **OpenAPI document and CORS** are enabled in the **Development** environment only; there is **no Swagger UI**
  (only the JSON document at `/openapi/v1.json`).
