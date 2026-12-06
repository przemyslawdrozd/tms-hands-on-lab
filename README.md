# TMS AI Engineering Lab

Hands-on training repository for **GitHub Copilot CLI and agentic software development**. It contains a deliberately
simplified road **Transportation Management System (TMS)**: an ASP.NET Core Web API, an Angular SPA and a SQLite
database.

> **Current state: Phase 1 — Shared Core.** This is a working, tested baseline application that the workshop tracks
> start from.

> ⚠️ **This is a training system, not a product.** It runs on `localhost` only, has **no authentication or
> authorization**, and contains **only synthetic data**. Do not deploy it, expose its ports, or enter real or
> personal data.

## Project goal

The goal is to give workshop participants a realistic but small codebase for practising AI-assisted engineering:
exploring code, implementing features, refactoring, testing and documenting. The shared core is intentionally
**simple and neutral**. It is a layered monolith without DDD, CQRS or messaging, so that later phases can introduce
or discover these patterns (see [ADR-0003](docs/decisions/0003-simple-monolith-shared-core.md) and
[ADR-0004](docs/decisions/0004-defer-ddd-and-cqrs.md)).

## Business domain

A road transport company plans, executes and settles transport orders:

| Area | What it does |
|---|---|
| **Transport Orders** | Create and edit (in Draft) → approve → assign vehicle → start shipment → deliver → settle. Cancellation is possible before transit. |
| **Fleet Management** | Vehicles (Van, LightTruck, HeavyTruck, Refrigerated), capacity and status; reservations with overlap protection; availability search |
| **Shipment Tracking** | Shipments and tracking events (departed, location update, delay, delivered) |
| **Freight Settlement** | Cost = distance × rate per km (per vehicle type, or overridden) + additional charges, in PLN |
| **Dashboard** | Order, shipment and vehicle counters; total transport costs; recent orders |

There are ten business rules, **BR-001 … BR-010**, plus generic `LIFECYCLE` transition checks. They are enforced
in the backend and reported in Problem Details as `ruleId`.

More detail:

- [Business overview](docs/domain/business-overview.md)
- [Business rules](docs/domain/business-rules.md)
- [Transport lifecycle](docs/domain/transport-lifecycle.md)
- [Ubiquitous language](docs/domain/ubiquitous-language.md)

## Technology stack

| Area | Technology (version) |
|---|---|
| Backend | .NET SDK 10.0.404 (`net10.0`), ASP.NET Core Web API 10, EF Core 10.0.15, SQLite (`Microsoft.EntityFrameworkCore.Sqlite` 10.0.15), `Microsoft.AspNetCore.OpenApi` 10.0.15 |
| Frontend | Angular 22.3 (standalone, signals, zoneless), TypeScript 6.0.3, RxJS 7.8.2, SCSS |
| Tests | xUnit 2.9.3 + `Microsoft.AspNetCore.Mvc.Testing` 10.0.15 (backend); Vitest 5.1.2 + jsdom (frontend, via `ng test`) |
| Tooling | Node.js 24 LTS, npm 11.16.0, `dotnet-ef` 10.0.15 (local tool), PowerShell scripts, GitHub Copilot CLI |

All versions: [docs/development/technology-versions.md](docs/development/technology-versions.md).

## High-level architecture

```mermaid
flowchart LR
    B[Browser] --> FE["Angular dev server<br/>localhost:4200<br/>(proxy /api, /health)"]
    FE --> API["ASP.NET Core API<br/>localhost:5080<br/>Controllers → Services → EF Core"]
    API --> DB[("SQLite<br/>src/Tms.Api/App_Data/tms-lab.db")]
```

The projects depend on each other as `Tms.Api → Tms.Infrastructure → Tms.Core`, and `Tms.Api → Tms.Core`.

- **Business logic** lives in `Tms.Core` services and in entity lifecycle methods.
- **Persistence** uses EF Core with SQLite. Reservation overlaps are guarded by database triggers and an optimistic
  concurrency token.
- **Errors** are returned as RFC 9457 Problem Details with a `ruleId`.

Details:

- [System overview](docs/architecture/system-overview.md)
- [Data model](docs/architecture/data-model.md)
- [API overview](docs/architecture/api-overview.md)
- [Architecture decisions](docs/decisions/README.md)

## Repository structure

```text
.config/dotnet-tools.json   Local .NET tools (dotnet-ef)
database/seed-data/         Synthetic seed data (JSON, embedded into Tms.Infrastructure)
docs/architecture/          System overview, data model, API overview
docs/decisions/             Architecture Decision Records (ADR-0001 … 0007)
docs/development/           Environment setup, technology versions
docs/domain/                Business overview, rules, lifecycle, ubiquitous language
docs/planning/              Phase plans and reports
docs/getting-started.md     Step-by-step guide for workshop participants
frontend/                   Angular 22 SPA (src/app: core, features, layout, shared)
labs/                       Workshop material (workshop-overview.md)
scripts/                    PowerShell: setup, start, reset database, run tests, prerequisite checks
src/Tms.Api/                ASP.NET Core Web API (controllers, ProblemDetails, OpenAPI, health)
src/Tms.Core/               Entities, enums, DTOs, exceptions, business services
src/Tms.Infrastructure/     EF Core DbContext, configurations, migrations, seeder
tests/Tms.UnitTests/        xUnit business-rule tests
tests/Tms.IntegrationTests/ xUnit API tests (WebApplicationFactory)
global.json                 Pinned .NET SDK (10.0.x)
Tms.slnx                    Solution file
```

## Environment requirements

- Windows 10/11 with PowerShell 7 (the scripts also work in Windows PowerShell 5.1).
- .NET SDK **10.0.x**. `global.json` pins 10.0.404 with `latestFeature` roll-forward.
- Node.js **24 LTS** and npm **11**.
- Git. The workshop also needs GitHub Copilot CLI.
- No database server, Docker, or global Angular CLI is needed.

To check and install prerequisites:

```powershell
pwsh -File .\scripts\check-prerequisites.ps1   # read-only check
pwsh -File .\scripts\setup-environment.ps1     # installs missing tools (asks first)
```

See [docs/development/environment-setup.md](docs/development/environment-setup.md).

## Quick start

The fastest path is to run the setup script once, then start the backend and frontend in two terminals:

```powershell
.\scripts\setup.ps1            # tools, NuGet, npm ci, database init
.\scripts\start-backend.ps1    # terminal 1 → http://localhost:5080
.\scripts\start-frontend.ps1   # terminal 2 → http://localhost:4200
```

For a step-by-step walkthrough with troubleshooting, see [docs/getting-started.md](docs/getting-started.md).

### Backend

```powershell
dotnet restore
dotnet build
dotnet run --project src/Tms.Api
```

The API listens on `http://localhost:5080`. It uses the `http` launch profile, which sets the `Development`
environment.

### Frontend

```powershell
cd frontend; npm ci; npm start
```

The Angular dev server listens on `http://localhost:4200` and proxies `/api` and `/health` to the API. Start the
backend first.

### Database preparation and reset

- **Automatic set-up.** On start-up, the API applies EF Core migrations and seeds an empty database automatically.
  Both steps are controlled by `Database:InitializeOnStartup` and `Database:Seed`.
- **Initialise only.** `dotnet run --project src/Tms.Api -- --init-db` migrates, seeds and then exits.
- **Database file.** `src/Tms.Api/App_Data/tms-lab.db`. It is git-ignored.
- **Reset to the initial seed.** Stop the API first, then run:

  ```powershell
  .\scripts\reset-database.ps1          # type RESET to confirm, or use -Force; -WhatIf previews
  ```

- **Seed content:**
  - 12 vehicles
  - 20 transport orders, covering every status
  - 13 reservations
  - 10 shipments with 32 tracking events
  - 3 settlements
  - 4 freight rates

  See [data model § Seeding](docs/architecture/data-model.md#5-seeding).

### Running tests

```powershell
dotnet test                              # backend unit + integration tests
cd frontend; npm run test:ci; cd ..      # frontend unit tests (Vitest, single run)
.\scripts\run-tests.ps1                  # both, with a summary (-BackendOnly / -FrontendOnly)
```

**Test status:** the results of the Phase 1 test run (counts, coverage of the business rules and any known
failures) are recorded in [docs/planning/phase-01-completion-report.md](docs/planning/phase-01-completion-report.md).

## Local endpoints

| What | URL |
|---|---|
| Frontend (Angular) | <http://localhost:4200> |
| REST API base | <http://localhost:5080/api> |
| OpenAPI JSON (Development only, no Swagger UI) | <http://localhost:5080/openapi/v1.json> |
| Health check | <http://localhost:5080/health> |
| Sample requests | [`src/Tms.Api/Tms.Api.http`](src/Tms.Api/Tms.Api.http) |

## Phase 1 scope (implemented)

**Backend**

- Five resource controllers with 23 endpoints:
  - transport orders, including the lifecycle actions approve, assign vehicle, cancel, start shipment and settlement
  - vehicles, including the availability search and reservation history
  - shipments and tracking events
  - settlements
  - the dashboard summary
- Business rules BR-001 to BR-010 and lifecycle checks, in transactional services.
- BR-003 is protected three ways: a service check, the vehicle `Version` concurrency token, and SQLite triggers.
- Problem Details with `ruleId` and `traceId`, an OpenAPI document, a `/health` check, and structured logging.

**Data**

- An EF Core migration, plus an idempotent seed loaded from embedded JSON.

**Frontend**

- An Angular SPA covering the dashboard, transport orders (list, form, details with actions), fleet (list,
  availability, form, details), tracking (shipments, events, delivery) and settlements (list, details, form with a
  cost preview).
- A global error interceptor and toast notifications.

**Automation and documentation**

- PowerShell scripts for setup, start, database reset and tests.
- Unit and integration tests (xUnit) and frontend unit tests (Vitest).
- Architecture, domain and decision documentation.

## Planned phases

| Phase | Name | Content |
|---|---|---|
| 0 | Environment ✔ | Toolchain verification and setup scripts ([report](docs/planning/phase-00-environment-report.md)) |
| 1 | Shared Core ✔ | This baseline ([plan](docs/planning/phase-01-implementation-plan.md)) |
| 2 | Greenfield Lab | Branch `lab/greenfield`: architecture design, DDD, spec-driven and agentic feature development |
| 3 | Legacy Lab | Branch `lab/legacy`: codebase discovery, reverse engineering, knowledge base, safe refactoring, bug fixing |
| 4 | AI Engineering Environment (partially delivered early) | Copilot customisation (instructions, prompts, agents, tooling) for the labs |
| 5 | Workshop Validation | End-to-end dry run of the workshop |

See [labs/workshop-overview.md](labs/workshop-overview.md) and
[ADR-0005](docs/decisions/0005-separate-greenfield-and-legacy-tracks.md).

## Known limitations

- **No security.** There is no authentication, authorization, user/role model or audit trail, and HTTP runs on
  localhost only.
- **No production hosting.** OpenAPI and CORS are enabled only in the `Development` environment. There is no
  Swagger UI, no HTTPS configuration, and no production build or hosting setup.
- **Limited data operations.** There is no paging, sorting or searching (only `?status=` filters), and no delete
  endpoints. Customers, drivers and carriers are not modelled as entities.
- **Simplified money.** There is a single currency (PLN), no taxes or invoices, and one freight rate per vehicle
  type.
- **SQLite constraints.**
  - There is a single writer.
  - Decimals are stored as `TEXT`, so decimal aggregation and comparison happen in memory.
  - There are no CHECK constraints; validation lives in the services.
- **Fixed ports.** The ports 5080 and 4200 are fixed (the CORS policy allows only 4200).
- **Shared database.** The demo database is shared by all local runs. Use `scripts\reset-database.ps1` to restore
  the seed.

## Phase 0 references

- [Environment setup guide](docs/development/environment-setup.md)
- [Technology versions](docs/development/technology-versions.md)
- [Phase 0 environment report](docs/planning/phase-00-environment-report.md)

## Disclaimer

This repository is **training material**. The application is intended to run on **localhost only**, has **no
authentication**, and uses **synthetic data only**: all companies, vehicles, registrations and orders are
fictitious. It is not intended for production use.
