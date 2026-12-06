# AGENTS.md

Universal, vendor-neutral rules for AI coding agents in this repository. Tool-specific files only point here.

## Project purpose and safety

- Training monolith for a road Transportation Management System (TMS). Runs **locally only**: ASP.NET Core on
  `localhost:5080`, Angular on `localhost:4200`, shared SQLite database. Data is synthetic; there is no security model.
- Do not add authentication, deployment configuration, hosting, or network exposure.

## Repository map

- `src/Tms.Api` - controllers, DI, Problem Details, OpenAPI, CORS, health checks, `--init-db` mode.
- `src/Tms.Infrastructure` - `TmsDbContext`, EF configurations, migrations, seed, SQLite converters, trigger SQL.
- `src/Tms.Core` - entities, enums, DTOs, exceptions, business services, `ITmsDbContext`.
- `frontend` - standalone, lazy-routed Angular app, features under `src/app/features`.
- `tests/Tms.UnitTests`, `tests/Tms.IntegrationTests` - xUnit; `scripts` - PowerShell helpers; `docs` - documentation.

## Commands

Run from the repository root in PowerShell unless noted.

```powershell
.\scripts\setup.ps1                  # restore tools/packages, npm ci, init DB
.\scripts\check-prerequisites.ps1
.\scripts\start-backend.ps1          # start first (5080), then the frontend (4200)
.\scripts\start-frontend.ps1
dotnet build                         # backend build; frontend: cd frontend; npm run build
.\scripts\run-tests.ps1              # all tests; -BackendOnly / -FrontendOnly
dotnet test Tms.slnx
dotnet test tests/Tms.UnitTests/Tms.UnitTests.csproj --filter "FullyQualifiedName~TransportOrderLifecycleTests"
dotnet test tests/Tms.IntegrationTests/Tms.IntegrationTests.csproj --filter "FullyQualifiedName~HostingTests"
cd frontend; npm run test:ci
cd frontend; npm run test:ci -- --include=src/app/features/dashboard/dashboard.spec.ts
cd frontend; npm run test:ci -- --filter="^Dashboard"
```

- There is **no lint task**. Do not invent one; rely on build, tests and `.editorconfig`.
- Checks: `http://localhost:5080/health`, `http://localhost:5080/openapi/v1.json`, `http://localhost:4200/`.
  Sample requests: `src/Tms.Api/Tms.Api.http`.

## Architecture invariants

- Layers: `Tms.Api -> Tms.Infrastructure -> Tms.Core` (and `Tms.Api -> Tms.Core`). `Tms.Core` must not depend on
  `Tms.Infrastructure`; services use `ITmsDbContext`, its DbSets and EF query types.
- Flow: Angular service -> controller -> business service -> `ITmsDbContext`/EF Core -> SQLite.
- No repositories or unit-of-work wrapper, no CQRS/MediatR/DDD patterns (ADR-0003, ADR-0004, ADR-0006).
- No FluentValidation or DataAnnotations: validate in services with `ValidationErrors`.
- Transport order status changes use entity lifecycle methods (`Approve`, `AssignVehicle`, `StartShipment`,
  `MarkDelivered`, `MarkSettled`, `Cancel`), never free status setters. Forbidden transitions throw
  `InvalidStatusTransitionException`.
- Business-rule failures use `BusinessRuleIds` and the existing exception types; the API maps them to RFC 9457
  Problem Details with `ruleId` and `traceId`. Keep `ruleId`, validation `errors` and `traceId` stable.
- Inject `TimeProvider`; no direct `DateTime.Now`/`UtcNow` for business timestamps. Normalize incoming dates with
  `UtcDateTime`.
- Multi-entity operations use explicit transactions with `PersistenceGuard.SaveAndCommitAsync` or `SaveAsync`, which
  translate concurrency and constraint errors into domain exceptions.
- BR-003 (vehicle reservations) is enforced at three levels: service overlap checks, `Vehicle.Version` optimistic
  concurrency, and SQLite triggers. Preserve all three where applicable.
- Read paths use `AsNoTracking().WithDetails()` (or matching query extensions); `DtoMapper` only exposes loaded
  navigations.
- JSON uses camelCase and string enum values. Keep C# DTOs (`src/Tms.Core/DTOs`) and `frontend/src/app/core/models`
  in sync.
- Entity/enum storage follows the Infrastructure configuration classes (decimal precision, enum strings).
- Frontend: standalone components, signals, `OnPush`, Reactive Forms, `inject()`, no NgRx or Angular Material; API
  calls only in `core/api/*.service.ts` with relative URLs (no hard-coded backend origin). Settlement preview must
  match backend calculation; the backend is authoritative. Details: `frontend/AGENTS.md`.

## Safety

- Never run `git init`, `git commit` or `git push`, including through aliases or scripts.
- Never reset or delete `src/Tms.Api/App_Data/tms-lab.db` (`.\scripts\reset-database.ps1`) without explicit user
  confirmation. Tests must never use it; they use in-memory or unique temporary SQLite databases.
- Files use CRLF line endings (`.editorconfig`). Do not reformat code you are not changing.

## Context map (read when)

Nested `AGENTS.md` files are not auto-loaded from the repo root by every tool; open them when the trigger applies.

| Read | When |
|---|---|
| `frontend/AGENTS.md` | Editing anything under `frontend/**` |
| `src/Tms.Infrastructure/AGENTS.md` | Changing entities, EF configuration or migrations |
| `tests/AGENTS.md` | Writing or changing backend tests |
| `docs/domain/business-rules.md`, `docs/domain/transport-lifecycle.md` | Changing lifecycle or BR-001..BR-010 behavior |
| `docs/domain/ubiquitous-language.md`, `docs/domain/business-overview.md` | Domain terminology and context |
| `docs/architecture/system-overview.md`, `data-model.md`, `api-overview.md` | Structure, schema or API changes |
| `docs/decisions/README.md` | Architecture decisions; the next ADR is 0008, keep the short format |
| `.scratch/<feature-slug>/spec.md`, `issues/` | Implementing a feature that has a local spec and tickets (git-ignored) |

## Feature Development Workflow

Use Spec-Driven Development for new features.

1. Explore the relevant codebase.
2. Clarify requirements using grill-with-docs.
3. Create a specification using to-spec.
4. Decompose work using to-tickets.
5. Implement using implement-spec.
6. Verify against the specification and coding standards.
7. Conduct a retrospective using retro.

Require human approval of the specification and tickets
before implementation.

Do not automatically advance through approval gates.

The skills live in `.agents/skills/` and are started by the user (`/grill-with-docs`, `/to-spec`, ...). Step 6 uses the
`code-review` skill. Specs, tickets and notes are saved in the git-ignored `.scratch/<feature-slug>/`.

## Definition of done

- `dotnet build` passes (and `npm run build` when the frontend changed).
- Relevant tests pass (`.\scripts\run-tests.ps1` or a targeted filter).
- Tests are added for new or changed business rules and behavior.
- Related docs (`docs/**`, ADRs, README) are updated.
