# Copilot instructions for TMS AI Engineering Lab

## Repository scope

This is a training monolith for a road Transportation Management System. It runs locally only: ASP.NET Core on
`localhost:5080`, Angular on `localhost:4200`, and a shared SQLite database.
Do not add authentication, deployment configuration, network exposure, or production-hosting features as part of
ordinary Phase 1 work. The system has synthetic data and no security model.

## Build, setup, and local commands

Run commands from the repository root in PowerShell unless noted.

```powershell
.\scripts\setup.ps1
.\scripts\check-prerequisites.ps1
.\scripts\start-backend.ps1
.\scripts\start-frontend.ps1
dotnet restore
dotnet build
dotnet run --project src/Tms.Api --launch-profile http
cd frontend
npm ci
npm start
npm run build
npm run test:ci
```

The setup script restores local tools, NuGet packages, npm dependencies, and initializes the local database. The
frontend and backend must use ports 4200 and 5080 respectively; start the backend before the Angular server.

Database initialization/reset:

```powershell
dotnet run --project src/Tms.Api -- --init-db
.\scripts\reset-database.ps1
```

Resetting the database permanently deletes the shared local data. Do not run it without explicit user confirmation.
The database file is `src/Tms.Api/App_Data/tms-lab.db`.

Tests:

```powershell
# Full combined suite
.\scripts\run-tests.ps1

# Backend only / frontend only
.\scripts\run-tests.ps1 -BackendOnly
.\scripts\run-tests.ps1 -FrontendOnly

# Full .NET test suite
dotnet test Tms.slnx

# One .NET test class or method
dotnet test tests/Tms.UnitTests/Tms.UnitTests.csproj --filter "FullyQualifiedName~TransportOrderLifecycleTests"
dotnet test tests/Tms.IntegrationTests/Tms.IntegrationTests.csproj --filter "FullyQualifiedName~HostingTests"

# Full frontend suite, or one spec file
cd frontend
npm run test:ci
npm run test:ci -- --include=src/app/features/dashboard/dashboard.spec.ts
npm run test:ci -- --filter="^Dashboard"
```

There is no configured lint task. Do not invent a lint command; use the build/test commands and existing format
configuration.

Useful verification endpoints: `http://localhost:5080/health`, `http://localhost:5080/openapi/v1.json`, and
`http://localhost:4200/`. API requests can be tried in `src/Tms.Api/Tms.Api.http`.

## Architecture

The solution is a three-project layered monolith:

- `Tms.Api -> Tms.Infrastructure -> Tms.Core`, plus `Tms.Api -> Tms.Core`.
- `Tms.Core` contains entities, lifecycle methods, enums, DTOs, exceptions, business services, and
  `ITmsDbContext`.
- `Tms.Infrastructure` contains `TmsDbContext`, EF Core configurations, migrations, seed initialization, SQLite
  converters, and the reservation-overlap trigger SQL.
- `Tms.Api` contains controllers, DI composition, Problem Details/error handling, OpenAPI, CORS, health checks,
  and the `--init-db` startup mode.
- `frontend` is a standalone, lazy-routed Angular application organized by feature under `src/app/features`.

The HTTP flow is Angular service -> controller -> business service -> `ITmsDbContext`/EF Core -> SQLite. There is
no repository layer or unit-of-work wrapper. Read `docs/architecture/system-overview.md` for the implementation
overview and `docs/domain/transport-lifecycle.md` plus `docs/domain/business-rules.md` before changing lifecycle or
BR-001 through BR-010 behavior.

The transport order lifecycle is modeled on entity methods such as `Approve`, `AssignVehicle`, `StartShipment`,
`MarkDelivered`, `MarkSettled`, and `Cancel`. Status changes must not be implemented as free status setters.

Multi-entity operations use explicit transactions and `PersistenceGuard.SaveAndCommitAsync` or
`PersistenceGuard.SaveAsync`. Concurrency and database constraints are translated into domain exceptions by
`PersistenceGuard`.

BR-003 is enforced at three levels: service overlap checks, `Vehicle.Version` optimistic concurrency, and SQLite
triggers. A change to vehicle reservations must preserve all three where applicable.

## Key conventions

- Business-rule failures must use `BusinessRuleIds` and the existing exception types. The API maps these to RFC 9457
  Problem Details with `ruleId` and `traceId`.
- Add field and cross-field validation to service code with `ValidationErrors`; this codebase does not use
  FluentValidation or DataAnnotations.
- Use entity lifecycle methods for transport status transitions and `InvalidStatusTransitionException` for forbidden
  transitions.
- Inject `TimeProvider` into services. Do not bypass it with direct `DateTime.Now`/`UtcNow` for business timestamps;
  normalize incoming dates through `UtcDateTime`.
- EF Core entities require explicit navigation loading before `DtoMapper` can expose related values. Use
  `AsNoTracking().WithDetails()` or matching query extensions for read paths.
- Keep `Tms.Core` independent of `Tms.Infrastructure`; services depend on `ITmsDbContext`, DbSets, and EF query
  types exposed through that interface.
- EF entities and enums are stored with existing configurations; decimal precision and enum string mappings must
  remain consistent with the Infrastructure configuration classes.
- The JSON contract uses camelCase property names and string enum values. Preserve `ruleId`, validation `errors`,
  and `traceId` behavior in API changes.
- Angular uses standalone components, signals, `OnPush` change detection, lazy-loaded feature routes, Reactive Forms,
  and `inject()`. It has no NgRx or Angular Material.
- Route parameters are passed with `input.required<T>()` and `withComponentInputBinding`; use route feature files
  and existing patterns rather than introducing a separate routing mechanism.
- API calls live in `frontend/src/app/core/api/*.service.ts`. Relative URLs rely on `proxy.conf.json` during
  development. Do not introduce a hard-coded backend origin.
- HTTP failures pass through `core/errors/error.interceptor.ts` and become `ApiError`; network/5xx failures are
  globally toasted, while feature code owns 4xx presentation.
- Keep settlement preview calculations aligned with backend settlement cost calculation, but treat the backend
  result as authoritative.
- Unit tests use real in-memory SQLite databases with migrations/triggers. Integration tests use
  `WebApplicationFactory<Program>` with a unique isolated SQLite file; never point tests at
  `src/Tms.Api/App_Data/tms-lab.db`.
- New architecture decisions should follow the short format in `docs/decisions/README.md` and use the next ADR
  number.
