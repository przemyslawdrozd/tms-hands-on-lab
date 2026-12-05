# Phase 0 - Environment Report

Date: 2026-12-04 · Workstation: Windows 11 Pro 10.0.26100, x64 · Shell: PowerShell 7.7.0

## 1. Initial environment state

| Technology | Detected | Status |
|---|---|---|
| Working directory | `C:\Users\drozdp\Documents\tms-hands-on-lab` - empty, not a Git repository | - |
| winget | v1.29.380 | READY |
| Git | 2.55.0.windows.2 | READY |
| .NET SDK | **none** - only runtimes `Microsoft.NETCore.App` 8.0.24 / 9.0.7 / 10.0.10 and WindowsDesktop | MISSING |
| ASP.NET Core Runtime | none | MISSING |
| Node.js | 24.18.0 (managed by nvm-windows 1.2.2, `C:\nvm4w\nodejs`) | READY |
| npm / npx | 11.16.0, `npm ping` OK | READY |
| Angular CLI / TypeScript (global) | not installed | OPTIONAL (not needed) |
| dotnet-ef | not installed | MISSING (local tool) |
| SQLite CLI | not installed | OPTIONAL |
| GitHub Copilot CLI | 1.0.120 | READY |
| VS Code | 1.149.0 | READY |
| NuGet / npm registries | reachable | READY |

## 2. Missing technologies

- .NET 10 SDK (blocking - runtime-only installation cannot build projects)
- ASP.NET Core 10 runtime (delivered with the SDK)
- dotnet-ef local tool
- SQLite CLI (optional)

## 3. Installations performed (with user approval)

| Tool | Version | Command | Scope |
|---|---|---|---|
| .NET SDK | 10.0.404 (runtime + ASP.NET Core 10.0.15) | `winget install --id Microsoft.DotNet.SDK.10 --exact --version 10.0.404 --source winget` | System |
| SQLite CLI | 3.54.1 | `winget install --id SQLite.SQLite --exact --source winget` | User |
| dotnet-ef | 10.0.15 | `dotnet new tool-manifest` + `dotnet tool install dotnet-ef --version 10.0.15` | Repository (local) |

Version selection: 10.0.404 is the latest 10.0 SDK in official release metadata (release 10.0.15,
2026-11-10, security release). dotnet-ef / EF Core 10.0.15 are the latest stable 10.0.x on nuget.org.

## 4. Final tool versions

See [technology-versions.md](../development/technology-versions.md). Summary: .NET SDK 10.0.404,
ASP.NET Core 10.0.15, EF Core 10.0.15, SQLite (embedded) 3.53.3, Node.js 24.18.0, npm 11.16.0,
Angular 22.3.2 / CLI 22.3.0, TypeScript 6.0.3, RxJS 7.8.2, xUnit 2.9.3, Vitest 5.1.2, Git 2.55.0,
Copilot CLI 1.0.120, SQLite CLI 3.54.1.

## 5. Smoke test results

All projects created in `.environment-check/` (git-ignored, not part of the TMS application).

| Test | What was verified | Result |
|---|---|---|
| A - C# / .NET | `dotnet new console -f net10.0`, restore, build, run -> `Hello, World!` (SDK 10.0.404 selected via `global.json`) | PASS |
| B - ASP.NET Core Web API | `dotnet new webapi -f net10.0`, build, run on `http://localhost:56726`, `GET /health` via `Invoke-RestMethod` -> `{"status":"ok"}` | PASS |
| C - EF Core + SQLite | EF Core Sqlite/Design 10.0.15; `dotnet ef migrations add InitialCreate`, `database update`, `migrations list`; physical `smoke.db` created; insert -> read in new DbContext -> update -> delete verified; `sqlite3` confirmed tables and `__EFMigrationsHistory` (ProductVersion 10.0.15); embedded SQLite 3.53.3 | PASS |
| D - xUnit | `dotnet new xunit -f net10.0`, restore, build, test -> 3 passed, 0 failed | PASS |
| E - Angular | `ng new` (CLI 22.3.0) with `--standalone --routing --style=scss --ssr=false --skip-git --test-runner=vitest --ai-config=none`; `npm ci`, `npm run build`, `ng test --watch=false` -> 2 passed; `ng serve` -> HTTP 200 | PASS |
| F - Frontend/Backend integration | Angular `HttpClient` -> dev proxy (`proxy.conf.json`, `/health` -> API) -> ASP.NET Core. Proxy returned `{"status":"ok"}`; headless Chrome rendered `Backend status: ok`; unit test with `HttpTestingController` passed | PASS |

Browser verification was performed with headless Chrome (`--dump-dom`); headless Edge produced no
output on this machine. No manual (interactive) browser check was performed.

All test processes (API PID 47660, `ng serve` PID 9344) were stopped; ports 56726 and 64117 are free.

## 6. Issues found

1. .NET SDK missing (runtime only) - resolved by installing SDK 10.0.404.
2. `dotnet new tool-manifest` in SDK 10 creates `dotnet-tools.json` in the repository root; moved to
   `.config/dotnet-tools.json` (still discovered by the SDK - verified).
3. Latest TypeScript on npm (7.0.2) is incompatible with Angular 22 (`>=6.0.0 <6.1.0`). Must not be
   installed independently; Angular pins 6.0.3.
4. npm 11 `allow-scripts` warning for `msgpackr-extract` (optional native module) - non-blocking.
5. New `PATH` entries (SQLite CLI) are not visible in terminals started before the installation.
6. Headless Edge `--dump-dom` produced no output; headless Chrome worked.

## 7. Environment changes

- System: .NET SDK 10.0.404 installed in `C:\Program Files\dotnet` (side by side; existing
  8.0/9.0/10.0.10 runtimes untouched). Adds .NET/ASP.NET Core/WindowsDesktop runtimes 10.0.15.
- User: SQLite CLI 3.54.1 (winget package folder added to user `PATH`).
- No changes to global Git / npm / NuGet configuration, Execution Policy, Windows Defender or Node.js.
- No global npm or dotnet tools installed.

## 8. Files created

```text
.config/dotnet-tools.json            dotnet-ef 10.0.15 (local tool)
.editorconfig
.gitignore                           incl. .environment-check/, *.db, node_modules/, bin/, obj/
global.json                          SDK 10.0.404, rollForward latestFeature, no prerelease
README.md
docs/development/environment-setup.md
docs/development/technology-versions.md
docs/planning/phase-00-environment-report.md
scripts/check-prerequisites.ps1      read-only check, exit 1 on missing required tools
scripts/setup-environment.ps1        guided setup, [y/N] per system install, -WhatIf, idempotent
```

Git: `git init` executed locally. No commits, branches, remotes or pushes.
Scripts tested in PowerShell 7.7 and Windows PowerShell 5.1, including simulated missing tools
(exit code 1, `RESTART REQUIRED` detection) and an idempotent re-run (no reinstall).

## 9. Unresolved items

- Terminals / Copilot CLI sessions opened before the installation do not see the new `PATH`
  (affects `sqlite3`). Restart the terminal, then run `pwsh -File .\scripts\check-prerequisites.ps1`.
- `Microsoft.AspNetCore.Mvc.Testing` not exercised in Phase 0 (planned for Phase 1).
- No interactive (non-headless) browser check performed.

## 10. Recommendations before Phase 1

1. Restart the terminal and Copilot CLI session; run `scripts/check-prerequisites.ps1` (expect exit 0).
2. Use `net10.0` and pin EF Core packages to 10.0.15 (same as `dotnet-ef`).
3. Create the Angular app with `npx --yes --package="@angular/cli@22.3.0" ng new ... --skip-git`
   (repository already initialised) and commit `package-lock.json`.
4. Consider Central Package Management (`Directory.Packages.props`) to keep NuGet versions aligned.
5. Decide between xUnit v2 (template default, 2.9.3) and xUnit v3 before creating test projects.
6. Keep or delete `.environment-check/` (git-ignored, ~reusable for re-validation).

## 11. Readiness matrix

| Component | Version | Installed | Smoke Test | Status |
|---|---|---|---|---|
| Windows x64 | 11 Pro 26100 | Yes | - | READY |
| PowerShell | 7.7.0 | Yes | scripts executed | READY |
| .NET SDK / C# compiler | 10.0.404 | Yes (Phase 0) | A | READY |
| ASP.NET Core | 10.0.15 | Yes (Phase 0) | B | READY |
| EF Core + dotnet-ef | 10.0.15 | Yes (local) | C | READY |
| SQLite (embedded) | 3.53.3 | NuGet | C | READY |
| SQLite CLI (optional) | 3.54.1 | Yes (Phase 0) | C (schema check) | READY (terminal restart needed) |
| xUnit | 2.9.3 | NuGet | D | READY |
| Node.js / npm | 24.18.0 / 11.16.0 | Yes | E | READY |
| Angular / CLI | 22.3.2 / 22.3.0 | npm (local) | E, F | READY |
| TypeScript / RxJS | 6.0.3 / 7.8.2 | npm (local) | E | READY |
| Full-stack integration | - | - | F | READY |
| Git | 2.55.0 | Yes | `git init` | READY |
| GitHub Copilot CLI | 1.0.120 | Yes | in use | READY |

## Final status: **READY WITH LIMITATIONS**

All required components are installed and verified by smoke tests. Limitations (non-blocking):
the current terminal must be restarted to pick up the new `PATH`, and the frontend was verified in a
headless browser only.
