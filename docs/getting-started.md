# Getting Started (Windows) — Workshop Participants

This guide takes you from a fresh clone to a running TMS: an API on port 5080 and the UI on port 4200, with a
seeded SQLite database. Everything runs locally.

> ⚠️ This is a training application. It runs on localhost only, has **no login or authorization**, and contains
> **only synthetic data**. Never expose it to a network or enter real data.

## 1. Prerequisites

| Tool | Required version | Check |
|---|---|---|
| Windows 10/11 with PowerShell 5.1 or 7+ | – | `$PSVersionTable.PSVersion` |
| .NET SDK | **10.0.x** (`global.json` pins 10.0.404, roll-forward `latestFeature`) | `dotnet --version` |
| Node.js | **24 LTS** (tested with 24.18.0) | `node --version` |
| npm | **11.x** (`packageManager: npm@11.16.0`) | `npm --version` |
| Git | any recent version | `git --version` |

**Not needed:**

- A global Angular CLI. The scripts use the project-local CLI from `frontend/node_modules`.
- SQL Server, Docker or a database server.
- A global `dotnet-ef`. It is a local tool in `.config/dotnet-tools.json`, restored with `dotnet tool restore`.

If you are missing any of these tools, see [development/environment-setup.md](development/environment-setup.md)
and run `scripts\check-prerequisites.ps1`.

> **PowerShell execution policy.** If scripts are blocked, allow local scripts for the current session only:
> `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass`.

## 2. One-time setup

Run these commands from the repository root:

```powershell
cd C:\path\to\tms-hands-on-lab
.\scripts\setup.ps1
```

`setup.ps1` performs these steps:

1. It checks the prerequisites.
2. It restores local .NET tools: `dotnet tool restore`.
3. It restores NuGet packages: `dotnet restore Tms.slnx`.
4. It installs frontend packages: `npm ci` in `frontend\`.
5. It creates, migrates and seeds the database: `dotnet run --project src\Tms.Api -- --init-db`.

The database file is `src\Tms.Api\App_Data\tms-lab.db`.

Options:

- `-SkipFrontend`: skip the npm install.
- `-SkipDatabase`: skip database initialisation.
- `-Help`: show usage.

<details>
<summary>Manual equivalent</summary>

```powershell
dotnet tool restore
dotnet restore
dotnet build
dotnet run --project src/Tms.Api -- --init-db   # optional: the API also migrates and seeds on start-up
cd frontend; npm ci; cd ..
```

</details>

## 3. Start the application

Use **two terminals**.

**Terminal 1 — backend:**

```powershell
.\scripts\start-backend.ps1
# or: dotnet run --project src/Tms.Api
```

Wait for `Now listening on: http://localhost:5080`. On start-up the API applies migrations and seeds an empty
database automatically.

**Terminal 2 — frontend:**

```powershell
.\scripts\start-frontend.ps1
# or: cd frontend; npm ci; npm start
```

Wait for `Local: http://localhost:4200/`. The script runs `npm ci` first if `node_modules` is missing, and warns
you if the backend is not reachable.

Stop each process with `Ctrl+C`.

## 4. URLs

| What | URL |
|---|---|
| Web UI (Angular) | <http://localhost:4200> |
| REST API | <http://localhost:5080/api/…> (e.g. <http://localhost:5080/api/transport-orders>) |
| OpenAPI document (Development only) | <http://localhost:5080/openapi/v1.json> |
| Health check | <http://localhost:5080/health> |
| Sample HTTP requests | `src\Tms.Api\Tms.Api.http` |

The UI calls `/api/...` on port 4200, and the Angular dev proxy (`frontend\proxy.conf.json`) forwards those calls
to port 5080.

## 5. Quick smoke test

```powershell
Invoke-RestMethod http://localhost:5080/health                # status: Healthy
(Invoke-RestMethod http://localhost:5080/api/transport-orders).Count   # 20 on a fresh database
Invoke-RestMethod http://localhost:5080/api/dashboard/summary
```

Then, in the UI:

1. Open **Transport orders** and select an `Approved` order, for example `TO-2026-0015`.
2. Pick an available vehicle and **Assign** it.
3. **Start shipment**.
4. In **Tracking**, add an event and then **Deliver**.
5. Back on the order, **Settle** it.
6. Check that the **Dashboard** reflects the changes.

## 6. Reset the database

The demo data changes as you work. To return to the initial seed:

1. Stop the backend first. The script refuses to run while port 5080 is in use.
2. Run:

   ```powershell
   .\scripts\reset-database.ps1          # asks you to type RESET
   .\scripts\reset-database.ps1 -Force   # no prompt
   .\scripts\reset-database.ps1 -WhatIf  # show what would be deleted
   ```

The script deletes only `tms-lab.db` and its `-wal`, `-shm` and `-journal` files in `src\Tms.Api\App_Data`, then
runs `--init-db`. To do it by hand: stop the API, delete the file, and start the API again.

## 7. Run the tests

```powershell
.\scripts\run-tests.ps1                 # backend + frontend, prints a summary table
.\scripts\run-tests.ps1 -BackendOnly    # dotnet test Tms.slnx
.\scripts\run-tests.ps1 -FrontendOnly   # npm run test:ci (Vitest, single run)
```

You can also run the tests directly:

- **Backend:** `dotnet test`. Unit tests use in-memory SQLite and integration tests use their own test database, so your
  `tms-lab.db` is not touched.
- **Frontend:** `cd frontend; npm run test:ci`. Use `npm test` for watch mode.

## 8. Troubleshooting

| Symptom | Fix |
|---|---|
| `dotnet`, `node` or `npm` is "not recognized" right after installing them | The PATH in the current terminal is stale. Open a new terminal, or refresh the PATH: `$env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')`. The repository scripts do this automatically. |
| `Failed to bind to address http://127.0.0.1:5080: address already in use` | Another API instance is running. Find it with `Get-NetTCPConnection -LocalPort 5080 -State Listen \| Select OwningProcess`, then stop it with `Stop-Process -Id <pid>`. Alternatively, close the other terminal. |
| `Port 4200 is already in use` | Another `ng serve` is running. Stop it (find its PID the same way with `-LocalPort 4200`) or answer the prompt to use a different port. Note that the API's CORS policy allows only 4200; the proxy still works on any port. |
| UI shows a "Network error — The TMS API could not be reached" toast, or the proxy returns an error | The backend is not running. Start `scripts\start-backend.ps1` and check <http://localhost:5080/health>. |
| `npm ci` prints warnings about install scripts (for example `msgpackr-extract`, `lmdb`, `esbuild`) or deprecated packages | These are harmless warnings about optional native install scripts and transitive dependencies. Continue unless `npm ci` exits with an error. |
| `npm ci` fails with `EUSAGE` / lock-file mismatch | Use npm 11 (`npm --version`). Do not delete `package-lock.json`. |
| `ng` is not recognized | Do not install it globally. Use `npm start` / `npm test` (or `npx ng …`) inside `frontend\`. |
| `SQLite Error: database is locked` or reset refuses to run | Stop the API (and any test run) before resetting or deleting the database. |
| `/openapi/v1.json` returns 404 | The API is not running in the `Development` environment. Use `scripts\start-backend.ps1` (launch profile `http`) or set `$env:ASPNETCORE_ENVIRONMENT='Development'`. |
| Data looks wrong after experiments | Run `scripts\reset-database.ps1`. |
| Scripts are blocked by the execution policy | `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` |

## 9. Next reading

- [README](../README.md): project overview
- [Architecture overview](architecture/system-overview.md), [data model](architecture/data-model.md),
  [API overview](architecture/api-overview.md)
- [Business overview](domain/business-overview.md), [business rules](domain/business-rules.md),
  [transport lifecycle](domain/transport-lifecycle.md)
- [Workshop overview](../labs/workshop-overview.md)
