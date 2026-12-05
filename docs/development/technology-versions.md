# Technology Versions

Verified on 2026-12-04 (Phase 0). "Installed" = present on the reference workstation.
"Selected" = version to use in Phase 1. Sources: official package registries listed below.

## Installed on the reference workstation

| Technology | Version | Scope | Installation method | Source | Verification |
|---|---|---|---|---|---|
| Windows | 11 Pro 10.0.26100, x64 | System | - | - | Verified |
| PowerShell | 7.7.0 (5.1 also supported by scripts) | System | pre-installed | - | Verified |
| .NET SDK | 10.0.404 | System | `winget install --id Microsoft.DotNet.SDK.10 --exact --version 10.0.404` | winget / download.microsoft.com | Verified (smoke tests A-D) |
| .NET Runtime | 10.0.15 (bundled with SDK) | System | with SDK | Microsoft | Verified |
| ASP.NET Core Runtime | 10.0.15 (bundled with SDK) | System | with SDK | Microsoft | Verified (smoke test B) |
| EF Core CLI (`dotnet-ef`) | 10.0.15 | Repository (local tool) | `dotnet tool restore` | nuget.org | Verified (smoke test C) |
| Node.js | 24.18.0 (LTS) | System, managed by nvm-windows 1.2.2 | pre-installed | nodejs.org | Verified (smoke test E/F) |
| npm | 11.16.0 | System (bundled with Node.js) | pre-installed | npmjs.com | Verified (`npm ping`) |
| Git | 2.55.0.windows.2 | System | pre-installed | git-scm.com | Verified |
| GitHub Copilot CLI | 1.0.120 | User | pre-installed (winget `GitHub.Copilot`) | GitHub | Verified |
| SQLite CLI (optional) | 3.54.1 | User | `winget install --id SQLite.SQLite --exact` | sqlite.org | Verified |
| Visual Studio Code (optional) | 1.149.0 | User | pre-installed | Microsoft | Verified |

## Selected for Phase 1 (project-level dependencies)

| Technology | Version | Scope | How it is added | Compatibility | Source | Verification |
|---|---|---|---|---|---|---|
| Target framework | `net10.0` | Project | `dotnet new ... --framework net10.0` | .NET 10 LTS | - | Verified |
| EF Core (`Microsoft.EntityFrameworkCore.Sqlite`, `.Design`) | 10.0.15 | NuGet package | `dotnet add package ... --version 10.0.15` | Matches runtime 10.0.15 and dotnet-ef 10.0.15 | nuget.org | Verified (smoke test C) |
| SQLite runtime (embedded) | 3.53.3 via `SQLitePCLRaw.bundle_e_sqlite3` 2.1.13 | NuGet (transitive) | via EF Core Sqlite provider | No server required | nuget.org | Verified (`select sqlite_version()`) |
| xUnit | 2.9.3 (`xunit`), `xunit.runner.visualstudio` 3.1.4, `Microsoft.NET.Test.Sdk` 17.14.1 | NuGet package | `dotnet new xunit` template defaults | net10.0 | nuget.org | Verified (smoke test D) |
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.x (match ASP.NET Core 10.0.15) | NuGet package | Phase 1 | - | nuget.org | Not verified in Phase 0 |
| Angular (`@angular/core`) | 22.3.2 | npm (project) | `ng new` with CLI 22.3.0 | Node ^22.22.3 \|\| ^24.15.0 \|\| >=26 | npmjs.com | Verified (smoke test E/F) |
| Angular CLI (`@angular/cli`) | 22.3.0 | npm (project / `npx`) | `npx --package=@angular/cli@22.3.0 ng ...` | as above | npmjs.com | Verified |
| TypeScript | 6.0.3 | npm (project) | installed by `ng new` | Angular 22 requires `>=6.0.0 <6.1.0` | npmjs.com | Verified |
| RxJS | 7.8.2 | npm (project) | installed by `ng new` | Angular 22 requires `^6.5.3 \|\| ^7.4.0` | npmjs.com | Verified |
| Vitest (Angular unit tests) | 5.1.2 | npm (project) | default `--test-runner=vitest` | Angular 22 default | npmjs.com | Verified |

## Phase 1 — actually used versions

These versions were read from the `*.csproj` files, `global.json`, `.config/dotnet-tools.json`,
`frontend/package.json` and `frontend/package-lock.json` at the end of Phase 1. All "Selected" versions above were
adopted unchanged.

### Backend (NuGet, all projects `net10.0`)

| Package | Version | Used by |
|---|---|---|
| .NET SDK (`global.json`) | 10.0.404, `rollForward: latestFeature` | all |
| `Microsoft.AspNetCore.OpenApi` | 10.0.15 | `Tms.Api` |
| `Microsoft.EntityFrameworkCore.Design` | 10.0.15 (private assets) | `Tms.Api` (migrations) |
| `Microsoft.EntityFrameworkCore` | 10.0.15 | `Tms.Core` |
| `Microsoft.EntityFrameworkCore.Sqlite` | 10.0.15 | `Tms.Infrastructure`, `Tms.UnitTests` |
| `Microsoft.Data.Sqlite.Core` | 10.0.15 (transitive) | via EF Core Sqlite |
| `SQLitePCLRaw.bundle_e_sqlite3` | 2.1.13 (transitive, SQLite 3.53.x) | via EF Core Sqlite |
| `Microsoft.OpenApi` | 2.13.0 (transitive) | via `Microsoft.AspNetCore.OpenApi` |
| `dotnet-ef` (local tool) | 10.0.15 | `.config/dotnet-tools.json` |
| `xunit` | 2.9.3 | both test projects |
| `xunit.runner.visualstudio` | 3.1.4 | both test projects |
| `Microsoft.NET.Test.Sdk` | 17.14.1 | both test projects |
| `coverlet.collector` | 6.0.4 | both test projects |
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.15 | `Tms.IntegrationTests` |

### Frontend (npm, `frontend/package.json` uses `~` ranges; versions below are from `package-lock.json`)

| Package | Version | Kind |
|---|---|---|
| `@angular/core`, `common`, `compiler`, `forms`, `platform-browser`, `router` | 22.3.2 | dependency |
| `@angular/compiler-cli` | 22.3.2 | devDependency |
| `@angular/cli`, `@angular/build` | 22.3.0 | devDependency (builder `@angular/build:application`, `:dev-server`, `:unit-test`) |
| `rxjs` | 7.8.2 | dependency |
| `tslib` | 2.9.1 | dependency |
| `typescript` | 6.0.3 | devDependency |
| `vitest` | 5.1.2 | devDependency (via `ng test`) |
| `jsdom` | 31.0.1 | devDependency (Vitest DOM environment) |
| `prettier` | 3.10.2 | devDependency |
| `vite` / `esbuild` | 8.4.1 / 0.28.2 | transitive (Angular build) |
| npm (`packageManager`) | 11.16.0 | – |

There is no `zone.js`: the app is zoneless and signal-based. There is no Angular Material, NgRx or other UI/state
library. The Angular CLI is used only from the project (`npm start`, `npm test`, `npx ng`); a global install is
not required.

## Compatibility notes

- **TypeScript**: latest on npm is 7.0.2, which is **not** supported by Angular 22. Do not install
  TypeScript independently - use the version pinned by the Angular project.
- **.NET SDK pinning**: `global.json` pins `10.0.404` with `rollForward: latestFeature`
  (accepts newer 10.0.x patches/feature bands, never 11.0) and `allowPrerelease: false`.
- **EF Core / dotnet-ef / runtime** must share the same 10.0.x patch where possible (currently 10.0.15).
- **Node.js** is managed by nvm-windows on the reference machine. Use `nvm install` / `nvm use` rather
  than winget to avoid conflicting installations.

## Sources

- .NET: https://learn.microsoft.com/dotnet/core/install/windows, release metadata
  `https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json`
  (10.0.15, 2026-11-10, SDK 10.0.404, security release)
- EF Core: https://learn.microsoft.com/ef/core/ , https://www.nuget.org/packages/dotnet-ef
- Angular compatibility: https://angular.dev/reference/versions
- Node.js: https://nodejs.org/
- SQLite: https://www.sqlite.org/
