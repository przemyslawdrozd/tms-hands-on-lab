# TMS

Transportation Management System for a road transport company: an ASP.NET Core Web API, an Angular SPA and a
SQLite database.

> ⚠️ **Training system.** It runs on `localhost` only, has **no authentication or authorization**, and contains
> **only synthetic data**. Do not deploy it, expose its ports, or enter real or personal data.

## Technology stack

| Area | Technology |
|---|---|
| Backend | .NET 10, ASP.NET Core Web API, EF Core, SQLite |
| Frontend | Angular, TypeScript, RxJS, SCSS |
| Tests | xUnit (backend), Vitest (frontend) |
| Tooling | Node.js, npm, `dotnet-ef` (local tool), PowerShell scripts |

Exact versions: [docs/development/technology-versions.md](docs/development/technology-versions.md).

## Repository structure

```text
database/   Seed data
docs/       Environment setup and getting started
frontend/   Angular application
labs/       Workshop material
scripts/    PowerShell helper scripts
src/        Backend projects
tests/      Backend tests
```

## Environment requirements

- Windows 10/11 with PowerShell 7 (Windows PowerShell 5.1 also works).
- .NET SDK **10.0.x** (pinned in `global.json`).
- Node.js **24 LTS** and npm **11**.
- Git and GitHub Copilot CLI.

```powershell
pwsh -File .\scripts\check-prerequisites.ps1   # read-only check
pwsh -File .\scripts\setup-environment.ps1     # installs missing tools (asks first)
```

See [docs/development/environment-setup.md](docs/development/environment-setup.md).

## Quick start

```powershell
.\scripts\setup.ps1            # tools, NuGet, npm ci, database init
.\scripts\start-backend.ps1    # terminal 1 → http://localhost:5080
.\scripts\start-frontend.ps1   # terminal 2 → http://localhost:4200
```

Start the backend first. Step-by-step guide with troubleshooting: [docs/getting-started.md](docs/getting-started.md).

### Database reset

The database file is `src/Tms.Api/App_Data/tms-lab.db` (git-ignored). To restore the initial data, stop the API and
run:

```powershell
.\scripts\reset-database.ps1          # type RESET to confirm, or use -Force; -WhatIf previews
```

### Running tests

```powershell
dotnet test                              # backend tests
cd frontend; npm run test:ci; cd ..      # frontend tests
.\scripts\run-tests.ps1                  # both, with a summary (-BackendOnly / -FrontendOnly)
```

## Local endpoints

| What | URL |
|---|---|
| Frontend | <http://localhost:4200> |
| REST API | <http://localhost:5080/api> |
| OpenAPI JSON (Development only) | <http://localhost:5080/openapi/v1.json> |
| Health check | <http://localhost:5080/health> |

## Workshop

See [labs/workshop-overview.md](labs/workshop-overview.md).

## Disclaimer

This repository is **training material**. All companies, vehicles, registrations and orders are fictitious. It is
not intended for production use.
