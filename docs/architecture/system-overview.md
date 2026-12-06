# TMS system overview

| Field | Value |
|---|---|
| View | AS-IS |
| Generated | 2026-12-06 |
| Evidence baseline | Current checked-out repository source and configuration; no history inspected |
| Scope | Backend components, project/layer dependencies, persistence boundary, and error handling |

## Architecture at a glance

The backend is a layered .NET monolith. ASP.NET Core controllers call business services in `Tms.Core`. Those services
use the EF Core `ITmsDbContext` interface directly; `Tms.Infrastructure` provides its SQLite-backed implementation.
The API project references both Core and Infrastructure, while Infrastructure references Core
(`src/Tms.Api/Tms.Api.csproj:18-19`, `src/Tms.Infrastructure/Tms.Infrastructure.csproj:4`).

```mermaid
flowchart LR
    client(["<b>HTTP client</b><br/>[External: browser/client]<br/>Calls API routes"])

    subgraph api["Tms.Api — ASP.NET Core API"]
        controllers["<b>Controllers</b><br/>[Component: ASP.NET Core]<br/>Transport orders, vehicles, shipments, settlements, dashboard"]
        errors["<b>TmsExceptionHandler</b><br/>[Component: ASP.NET Core]<br/>Maps exceptions to Problem Details"]
        health["<b>Health endpoint</b><br/>[Component: ASP.NET Core]<br/>Database reachability at /health"]
    end

    subgraph core["Tms.Core — business services and persistence contract"]
        services["<b>Business services</b><br/>[Component: C#]<br/>Orders, assignment, vehicles, shipments, settlements, dashboard"]
        guard["<b>PersistenceGuard</b><br/>[Component: C#]<br/>Save/commit and selected DB error translation"]
        contract["<b>ITmsDbContext</b><br/>[Component: EF Core interface]<br/>DbSets, SaveChangesAsync, transaction boundary"]
    end

    subgraph infrastructure["Tms.Infrastructure — persistence implementation"]
        context["<b>TmsDbContext</b><br/>[Component: EF Core]<br/>Maps Core DbSets and conventions"]
        sqlite[("<b>TMS database</b><br/>[Store: SQLite]<br/>Schema, indexes, foreign keys, triggers")]
    end

    client -- "HTTP requests" --> controllers
    controllers -- "constructor-injected service calls" --> services
    services -- "EF Core DbSets / transactions" --> contract
    services -- "save or commit operations" --> guard
    guard -- "SaveChangesAsync" --> contract
    context -. "implements" .-> contract
    context -- "EF Core SQLite provider" --> sqlite
    health -- "CanConnectAsync" --> context
    errors -- "database rule translation" --> guard
    errors -- "RFC 9457 response" --> client

    classDef external fill:#999999,stroke:#6b6b6b,color:#fff
    classDef container fill:#438dd5,stroke:#2e6295,color:#fff
    classDef component fill:#85bbf0,stroke:#5d82a8,color:#000
    class client external
    class sqlite container
    class controllers,errors,health,services,guard,contract,context component
```

**Legend:** Solid arrows show request/data flow or a dependency; dotted arrows identify the implementation of an
interface. Project boundaries are the `Tms.Api`, `Tms.Core`, and `Tms.Infrastructure` subgraphs.

## Components and dependencies

| Layer / component | Responsibility and dependencies | Evidence |
|---|---|---|
| `Tms.Api` | Registers persistence, business services, and API services; configures exception handling and maps controllers and health checks. | `src/Tms.Api/Program.cs:8-12`, `src/Tms.Api/Program.cs:31-41` |
| Controllers | HTTP entry points route requests to Core services. The five controller groups expose transport orders, vehicles, shipments, settlements, and dashboard operations. | `src/Tms.Api/Controllers/TransportOrdersController.cs:9-17`, `src/Tms.Api/Controllers/VehiclesController.cs:9-13`, `src/Tms.Api/Controllers/ShipmentsController.cs:9-13`, `src/Tms.Api/Controllers/SettlementsController.cs:7-11`, `src/Tms.Api/Controllers/DashboardController.cs:7-11` |
| Business services | Implement transport-order operations, vehicle assignment/fleet, shipment tracking and delivery, settlement, and dashboard reads. They depend on `ITmsDbContext`; DI registers them as scoped services. | `src/Tms.Api/Configuration/PersistenceConfiguration.cs:33-42`, `src/Tms.Core/Services/TransportOrderService.cs:12-13`, `src/Tms.Core/Services/VehicleAssignmentService.cs:11-13`, `src/Tms.Core/Services/ShipmentService.cs:11-12`, `src/Tms.Core/Services/SettlementService.cs:10-11`, `src/Tms.Core/Services/DashboardService.cs:9` |
| `ITmsDbContext` | Core-owned persistence contract exposes EF Core `DbSet<T>` properties, `SaveChangesAsync`, and `BeginTransactionAsync`; it is not a generic repository abstraction. | `src/Tms.Core/Interfaces/ITmsDbContext.cs:8-32` |
| `PersistenceGuard` | Wraps persistence saves/commits and translates recognized concurrency, reservation-overlap, and duplicate-settlement failures into business-rule exceptions. | `src/Tms.Core/Services/PersistenceGuard.cs:8-37`, `src/Tms.Core/Services/PersistenceGuard.cs:39-59` |
| `TmsDbContext` | Infrastructure implements the Core interface, discovers entity configurations in its assembly, and applies UTC value conversions to date-time properties. | `src/Tms.Infrastructure/Persistence/TmsDbContext.cs:8-9`, `src/Tms.Infrastructure/Persistence/TmsDbContext.cs:26-38` |
| SQLite | Persistence provider is configured through `UseSqlite`; the default configured file is `App_Data/tms-lab.db`. | `src/Tms.Api/Configuration/PersistenceConfiguration.cs:16-26`, `src/Tms.Api/appsettings.json:10-16` |

The resulting compile-time project direction is `Tms.Api -> Tms.Infrastructure -> Tms.Core`, with an additional
`Tms.Api -> Tms.Core` reference. Core's persistence interface contains EF Core query and transaction types, and its
services use DbSets directly (`src/Tms.Api/Tms.Api.csproj:18-19`,
`src/Tms.Infrastructure/Tms.Infrastructure.csproj:4`,
`src/Tms.Core/Interfaces/ITmsDbContext.cs:1-4`, `src/Tms.Core/Interfaces/ITmsDbContext.cs:10-31`).
There is no repository layer or unit-of-work wrapper in this path.

## Request, startup, and error paths

- **API path:** Controllers accept HTTP requests and invoke injected Core services; for example, the transport-order
  controller delegates order creation and approval to `TransportOrderService`, and assignment to
  `VehicleAssignmentService` (`src/Tms.Api/Controllers/TransportOrdersController.cs:30-62`).
- **Persistence path:** Services query and mutate the `ITmsDbContext` DbSets, then use `PersistenceGuard` for saves;
  multi-entity operations can use its explicit transaction/commit method
  (`src/Tms.Core/Interfaces/ITmsDbContext.cs:10-31`,
  `src/Tms.Core/Services/PersistenceGuard.cs:11-24`).
- **Exception path:** The API pipeline installs `UseExceptionHandler`; `TmsExceptionHandler` maps validation failures
  to 400, not-found failures to 404, business-rule/concurrency/recognized persistence failures to 409, and unexpected
  exceptions to 500. The shared Problem Details configuration adds a trace ID
  (`src/Tms.Api/Program.cs:31-32`, `src/Tms.Api/Middleware/TmsExceptionHandler.cs:36-115`,
  `src/Tms.Api/Configuration/ApiConfiguration.cs:22-29`).
- **Health path:** `/health` includes a database check using `CanConnectAsync`; an unreachable database produces an
  unhealthy check (`src/Tms.Api/Configuration/ApiConfiguration.cs:47-60`,
  `src/Tms.Api/Configuration/DatabaseHealthCheck.cs:6-22`).
- **Initialization path:** Configured startup initialization and `--init-db` both invoke `DatabaseInitializer`,
  which applies pending migrations and optionally seeds (`src/Tms.Api/Program.cs:3-28`,
  `src/Tms.Infrastructure/Seed/DatabaseInitializer.cs:7-21`).

## Architecture status and observations

- This document describes the existing layered monolith, not the repository's future target architecture. The
  architecture instruction file states Modular Monolith, DDD, and CQRS as target-state standards and explicitly
  distinguishes them from the current layered monolith
  (`.github/instructions/architecture.instructions.md:1-15`).
- Current service persistence is direct EF Core DbSet access via `ITmsDbContext`; do not infer repositories,
  MediatR/CQRS, or module isolation from the layer names
  (`src/Tms.Core/Interfaces/ITmsDbContext.cs:8-31`).
- `TmsExceptionHandler` also calls Core's `PersistenceGuard.Translate` for recognized `DbUpdateException`s, so the
  cross-layer error mapping has a direct dependency from API middleware to a Core service helper
  (`src/Tms.Api/Middleware/TmsExceptionHandler.cs:86-93`).
- A schema/model discrepancy regarding settlement uniqueness is documented in
  [Data model](data-model.md#suspected-schema-discrepancy); no repair is proposed here.

## Assumptions and open questions

- The external HTTP client in the diagram denotes callers of the ASP.NET Core routes; the diagram intentionally does
  not claim a particular browser screen or client workflow.
- This is a source-derived view. The configured database file was not opened or inspected.
