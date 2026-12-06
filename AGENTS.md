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
- No repositories or unit-of-work wrapper, no CQRS/MediatR/DDD patterns.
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
- Vehicle reservation overlaps are prevented at three levels: service overlap checks, `Vehicle.Version` optimistic
  concurrency, and SQLite triggers. Preserve all three where applicable.
- Read paths use `AsNoTracking().WithDetails()` (or matching query extensions); `DtoMapper` only exposes loaded
  navigations.
- JSON uses camelCase and string enum values. Keep C# DTOs (`src/Tms.Core/DTOs`) and `frontend/src/app/core/models`
  in sync.
- Entity/enum storage follows the Infrastructure configuration classes (decimal precision, enum strings).
- Frontend: standalone components, signals, `OnPush`, Reactive Forms, `inject()`, no NgRx or Angular Material; API
  calls only in `core/api/*.service.ts` with relative URLs (no hard-coded backend origin). Settlement preview must
  match backend calculation; the backend is authoritative. Details: `frontend/AGENTS.md`.

## Required change workflow

1. Understand the relevant business context using the focused documents in the Context map and any applicable
   nested `AGENTS.md`.
2. Trace the existing implementation, callers and dependencies across the affected layers.
3. Identify affected business rules, lifecycle transitions, contracts, persistence safeguards, tests and regression risks.
4. Record a concise impact plan before implementation; use the change-impact-analysis skill for cross-layer, rule,
   API or persistence changes. Resolve open behavior decisions before changing them.
5. Preserve existing behavior unless the requested change explicitly changes it.
6. Validate with the smallest relevant automated tests, then required build checks.
7. Update the affected documentation and keep DTOs and frontend models aligned.

## Safety

- Never run `git init`, `git commit` or `git push`, including through aliases or scripts.
- Work only on the current branch and the current state of the code (the latest commit plus uncommitted changes).
  Do not inspect git history: no `git log`, `git show`, `git blame`, `git reflog`, diffs against earlier commits, or
  checking out older revisions. Do not look at other branches, tags, remotes or stashes: no `git branch -a/-r`,
  `git checkout`/`git switch`, `git fetch`/`git pull`, `git diff <other-ref>`, `git ls-remote`, `git worktree`,
  `git stash list/show`, reading `.git/` directly, or fetching other refs through `gh` or GitHub tools.
  `git status` and `git diff` / `git diff HEAD` for uncommitted changes are allowed.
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
| `docs/README.md` | Changing TMS behavior or docs; select only relevant knowledge-base pages |
| `docs/architecture/system-overview.md` | Changing project boundaries, dependency injection or layer structure |
| `docs/architecture/data-model.md` | Changing entities, EF mappings, migrations, indexes, triggers or seed data |
| `docs/architecture/api-overview.md` | Changing controllers, DTOs, endpoints or Problem Details |
| `docs/domain/transport-lifecycle.md`, `docs/domain/business-rules.md` | Changing status transitions or business-service behavior |
| `docs/domain/workflows.md` | Changing an end-to-end workflow across frontend, API and persistence |
| `docs/analysis/test-coverage.md`, `docs/analysis/open-questions.md`, `docs/analysis/suspected-defects.md` | Planning tests or investigating a behavior gap |

## Definition of done

- `dotnet build` passes (and `npm run build` when the frontend changed).
- Relevant tests pass (`.\scripts\run-tests.ps1` or a targeted filter).
- Tests are added for new or changed business rules and behavior.
- Related docs (`docs/**`, README) are updated.
