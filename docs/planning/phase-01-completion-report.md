# Phase 1 — Shared Core: Completion Report

Date: 2026-12-04 · Status: **COMPLETE** (with the limitations listed in §12–13)
Plan: [phase-01-implementation-plan.md](phase-01-implementation-plan.md) · Environment: [phase-00-environment-report.md](phase-00-environment-report.md)

## 1. Delivered functionality

| Area | Functionality | State |
|---|---|---|
| Transport Orders | list + status filter, details, create, edit (Draft only), approve, assign vehicle, cancel, start shipment | Implemented & verified (API + UI) |
| Fleet Management | list, details, create, edit, availability query, reservation history; reservations are created by assign-vehicle, released by cancel and completed by deliver (no dedicated reservation endpoints) | Implemented & verified (API + automated tests); vehicle create/edit and availability **UI** implemented but not exercised in the browser run |
| Shipment Tracking | shipment list/details, event timeline, add event, deliver | Implemented & verified (API + UI) |
| Freight Settlement | cost calculation, settlement with additional charges, list, details | Implemented & verified (API + UI) |
| Dashboard | 7 KPIs + recent orders from `/api/dashboard/summary` | Implemented & verified (UI values == API) |
| Lifecycle | Draft → Approved → Assigned → InTransit → Delivered → Settled, Cancel from Draft/Approved/Assigned | Implemented & verified (44 lifecycle unit tests + e2e) |
| Business rules BR-001…BR-010 | see [business-rules.md](../domain/business-rules.md) | Implemented & verified (each rule has unit + integration tests) |
| Persistence | SQLite, one `TmsDbContext`, `InitialCreate` migration, BR-003 triggers, BR-007 unique index, deterministic idempotent seed | Implemented & verified |
| API cross-cutting | ProblemDetails (+`ruleId`, `traceId`), global exception handler, validation, `ILogger` logging, OpenAPI JSON, `/health` | Implemented & verified |
| Cancel via UI | button + reason dialog | Implemented, **not exercised in the browser run** (cancel verified via API/integration tests) |
| `/health` 503 path | unhealthy DB → 503 | Implemented, not verified by a test |
| Not implemented (by design) | auth, Swagger UI, invoicing/taxes, Greenfield/Legacy branches, Phase 2+ features | Not in scope |

## 2. Final architecture

Simple layered monolith ([system-overview.md](../architecture/system-overview.md)):
Angular SPA (dev server :4200, proxy `/api`, `/health`) → ASP.NET Core API `Tms.Api` (:5080, controllers, exception handler)
→ `Tms.Core` (entities with lifecycle methods, services, DTOs, exceptions, `ITmsDbContext`) → `Tms.Infrastructure`
(`TmsDbContext`, configurations, migrations, seeder) → SQLite file `src/Tms.Api/App_Data/tms-lab.db`.
No repositories over EF Core (ADR-0006); concurrency per ADR-0007 (SQLite single writer + `Vehicle.Version` token + triggers).

## 3. Technologies & versions

.NET SDK 10.0.404 · ASP.NET Core / EF Core (Sqlite, Design) 10.0.15 · Microsoft.AspNetCore.OpenApi 10.0.15 ·
dotnet-ef 10.0.15 (local tool) · SQLite (embedded) 3.53.x · xUnit 2.9.3 · Microsoft.AspNetCore.Mvc.Testing 10.0.15 ·
Node 24.18.0 / npm 11.16.0 · Angular 22.3.x (CLI 22.3.0, project-local) · TypeScript 6.0.x · RxJS 7.8.2 · Vitest 5.1.2.
Details: [technology-versions.md](../development/technology-versions.md). No Angular Material, no MediatR/AutoMapper/FluentValidation/Swashbuckle.

## 4. Projects

`Tms.slnx`: `src/Tms.Core`, `src/Tms.Infrastructure`, `src/Tms.Api`, `tests/Tms.UnitTests`, `tests/Tms.IntegrationTests`;
`frontend/` (Angular). Seed JSON: `database/seed-data/*.json` (embedded resources).

## 5. Endpoints

Full reference: [api-overview.md](../architecture/api-overview.md), samples: `src/Tms.Api/Tms.Api.http`.

- Transport orders: `GET /api/transport-orders[?status=]`, `GET /{id}`, `POST`, `PUT /{id}`, `POST /{id}/approve`,
  `/{id}/assign-vehicle`, `/{id}/cancel`, `/{id}/start-shipment`, `/{id}/settlement`
- Vehicles: `GET /api/vehicles[?status=]`, `GET /{id}`, `POST`, `PUT /{id}`, `GET /available`, `GET /{id}/reservations`
- Shipments: `GET /api/shipments[?status=]`, `GET /{id}`, `POST /{id}/events`, `GET /{id}/events`, `POST /{id}/deliver`
- Settlements: `GET /api/settlements`, `GET /{id}` · Dashboard: `GET /api/dashboard/summary`
- `GET /health`, `GET /openapi/v1.json` (Development)

## 6. Build results

| Build | Result |
|---|---|
| `dotnet build Tms.slnx --no-incremental` | ✅ 0 warnings, 0 errors |
| `npx ng build` (production) | ✅ success, within budgets (initial ≈ 313 kB raw / ≈ 85 kB transfer) |

## 7–8. Test results

| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| `Tms.UnitTests` (domain + services on SQLite `:memory:`) | 174 | 0 | 0 |
| `Tms.IntegrationTests` (WebApplicationFactory + isolated SQLite file per factory) | 66 | 0 | 0 |
| Angular (Vitest, 12 spec files) | 61 | 0 | 0 |
| **Total** | **301** | **0** | **0** |

Integration suite was run 3× by its author without flakiness (63 tests at the time) and again after adding 3 tests
(duplicate registration 400, reserved-vehicle → Maintenance 409 BR-010, start-shipment 409 BR-003 when vehicle is on
another shipment). `scripts/run-tests.ps1` → `ALL TESTS PASSED`.

## 9. Business scenario validation

| Channel | Result |
|---|---|
| API via Angular proxy (:4200) | ✅ TO-2026-0021: create 201 → approve → available (10 vehicles) → assign WE 101TA → start 201 → event 201 → deliver → settlement 201 (1327.50 + 150.00 = **1477.50 PLN**) → status **Settled**; repeat settlement 409 BR-007 |
| API direct (:5080) | ✅ TO-2026-0023, identical result |
| Rejections | ✅ BR-002 409, BR-008 400 with `errors.plannedDeliveryDate`, all with `application/problem+json`, `ruleId`, `traceId` |
| UI (headless Chrome 158 driven via DevTools Protocol, 17/17 steps) | ✅ dashboard KPIs == API; empty/invalid form validation messages; TO-2026-0025 created via form → approve → assign via picker → start → ShipmentDelayed event → deliver → settle with 150.50 PLN charge (960.00 + 150.50 = **1110.50 PLN**) → order detail **Settled**; fleet/tracking/settlement lists match API; rejected operation shows error toast + BR-003 alert; no console errors |
| Automated | ✅ `EndToEndScenarioTests` (integration) and `FullLifecycleServiceTests` (unit) |
| Scripts | ✅ `setup.ps1`, `reset-database.ps1 -Force`, `run-tests.ps1` executed successfully; database re-seeded afterwards (12 vehicles, 20 orders) |

Screenshots of the UI run are kept locally in the git-ignored `.environment-check/phase1-e2e/screenshots/`.

## 10. How to run

```powershell
.\scripts\setup.ps1            # tools, packages, npm ci, database
.\scripts\start-backend.ps1    # http://localhost:5080  (or: dotnet run --project src/Tms.Api)
.\scripts\start-frontend.ps1   # http://localhost:4200  (or: cd frontend; npm ci; npm start)
.\scripts\run-tests.ps1
.\scripts\reset-database.ps1 -Force
```

See [getting-started.md](../getting-started.md).

## 11. Architecture decisions

ADR-0001 SQLite · ADR-0002 Angular · ADR-0003 simple monolith as Shared Core · ADR-0004 defer DDD/CQRS ·
ADR-0005 separate Greenfield/Legacy tracks · ADR-0006 DbContext without repositories · ADR-0007 reservation concurrency strategy
([index](../decisions/README.md)). Contract refinements made during implementation: plan §11.

## 12. Known limitations

- Local training use only: no authentication/authorization, HTTP only, localhost, synthetic data.
- OpenAPI JSON only in Development; no Swagger/Scalar UI (no extra dependency).
- Decimals stored as TEXT in SQLite → decimal filters/sums are evaluated in memory (fine at lab scale).
- Concurrency guarantee relies on SQLite's single-writer model + triggers + `Vehicle.Version`; a different database would need a re-evaluation (ADR-0007).
- Seed dates are fixed (Nov 2026 – Jan 2027); "active" shipments do not move with the wall clock.
- UI cosmetics: amounts render as `PLN7,044.50` (Angular `currency` with code, en-US); toasts can stack; UI requires a tracking-event description (API treats it as optional).
- Through the dev proxy, the `Location` header points to `http://localhost:5080/...` (not used by the SPA).
- Error responses may lack CORS headers when the API is called cross-origin (the proxy avoids this).
- `npm ci` prints `allow-scripts` warnings for esbuild, lmdb, @parcel/watcher, msgpackr-extract (non-blocking).
- One transient `EBUSY` from `npm ci` (Windows file lock) was observed; a retry succeeded.

## 13. Open issues & risks

- No dedicated automated test for: vehicle-update `LIFECYCLE` 409, duplicate registration on update, `/health` 503.
- UI paths not exercised in the browser run: cancel, vehicle create/edit, availability search (covered by API tests only).
- Workshop machines may differ (Node version managers, corporate proxies, antivirus file locks) — `check-prerequisites.ps1` mitigates.
- Git: repository initialized, **nothing committed** (awaiting user consent); no remote, branches `lab/greenfield` / `lab/legacy` not created.

## 14. Recommendations for Phase 2 and Phase 3

- Commit this baseline (e.g. tag `shared-core-v1`) before branching `lab/greenfield` and `lab/legacy` from the same commit.
- Greenfield: use the documented BRs and ubiquitous language as specs; candidates are aggregates around `TransportOrder`/`Vehicle`, explicit domain events replacing tracking side effects, and module boundaries per business area.
- Legacy: derive the legacy variant from this baseline by controlled degradation documented in a private instructor guide, keeping the same seed data and UI so participants can compare behaviour; keep the integration suite as a safety net for refactoring exercises.
- Add a lightweight cross-platform start (e.g. `dotnet`/`npm` scripts are already OS-neutral; shell scripts are Windows-only).
- Consider a browser e2e tool (e.g. Playwright) only if workshops need it — the Phase 1 UI run used an ad-hoc CDP script.
