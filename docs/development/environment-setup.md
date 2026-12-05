# Environment Setup (Windows)

Step-by-step guide for preparing a clean Windows workstation for the TMS AI Engineering Lab.

## 1. System requirements

- Windows 10 1809+ or Windows 11, x64 or ARM64
- PowerShell 7.x recommended (scripts also work in Windows PowerShell 5.1)
- Windows Package Manager (`winget`, part of "App Installer")
- Internet access to `api.nuget.org`, `registry.npmjs.org`, `download.microsoft.com`
- No administrator session required - installers request elevation (UAC) when needed
- **Not required**: Visual Studio, SQL Server, Docker, WSL, global Angular CLI

## 2. Required versions

| Tool | Required | Install scope |
|---|---|---|
| .NET SDK | 10.0.x, >= 10.0.404 (see `global.json`) | System |
| Node.js | `^22.22.3 \|\| ^24.15.0 \|\| >=26.0.0` (24 LTS recommended) | System |
| npm | >= 8 (minimum checked by `check-prerequisites.ps1`); **11.x recommended** (`frontend/package.json` declares `packageManager: npm@11.16.0`, bundled with Node.js 24) | System |
| Git | >= 2.40 | System |
| dotnet-ef | 10.0.15 | Repository (local tool) |
| Angular CLI | 22.3.0 | Repository (npm / npx) |
| SQLite CLI | any (optional) | User |

Full list: [technology-versions.md](technology-versions.md).

## 3. Automated setup

```powershell
# Read-only check; exit code 1 when a required prerequisite is missing
pwsh -File .\scripts\check-prerequisites.ps1

# Preview actions without changing anything
pwsh -File .\scripts\setup-environment.ps1 -WhatIf

# Interactive setup: asks [y/N] before every system installation, then restores local tools
pwsh -File .\scripts\setup-environment.ps1

# Include optional tools (SQLite CLI)
pwsh -File .\scripts\setup-environment.ps1 -IncludeOptional
```

If your Execution Policy blocks local scripts, run them for the current process only:
`pwsh -ExecutionPolicy Bypass -File .\scripts\check-prerequisites.ps1`. Do not change the policy globally.

## 4. Manual installation

### System-wide (once per machine)

```powershell
# .NET 10 SDK (includes the C# compiler, .NET runtime and ASP.NET Core runtime)
winget show --id Microsoft.DotNet.SDK.10 --exact
winget install --id Microsoft.DotNet.SDK.10 --exact --source winget

# Git
winget install --id Git.Git --exact --source winget

# Node.js LTS - only if you do NOT use a Node version manager
winget show --id OpenJS.NodeJS.LTS --exact    # check the version first
winget install --id OpenJS.NodeJS.LTS --exact --source winget

# Node.js with nvm-windows (if already installed)
nvm install 24
nvm use 24

# Optional: SQLite CLI
winget install --id SQLite.SQLite --exact --source winget
```

### Repository-local (no system changes)

```powershell
dotnet tool restore            # installs dotnet-ef 10.0.15 from .config/dotnet-tools.json
dotnet tool list --local
dotnet ef --version
```

NuGet packages (EF Core, xUnit, ...) and npm packages (Angular, TypeScript, RxJS) are referenced by the
projects (Phase 1) and restored with `dotnet restore` / `npm ci` - or all at once with `.\scripts\setup.ps1`.

## 5. Verification

```powershell
dotnet --version          # 10.0.404 or newer 10.0.x
dotnet --list-sdks
dotnet --list-runtimes    # Microsoft.AspNetCore.App 10.0.x
dotnet new list           # console, webapi, classlib, xunit templates
node --version            # v24.x
npm --version
npm ping
git --version
dotnet ef --version       # 10.0.15
npx --yes --package="@angular/cli@22.3.0" ng version
sqlite3 --version         # optional
```

## 6. PATH configuration

- Installers update `PATH` for **new** processes only. After installing, close and reopen the
  terminal (and VS Code / Copilot CLI sessions started from it).
- `check-prerequisites.ps1` reports `RESTART REQUIRED` when a tool exists on disk but is not
  visible in the current session.
- To refresh `PATH` in the current PowerShell session without restarting:

  ```powershell
  $env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')
  ```

- Expected locations: `C:\Program Files\dotnet`, `C:\Program Files\Git\cmd`,
  `C:\Program Files\nodejs` (or `C:\nvm4w\nodejs` with nvm-windows),
  `%LOCALAPPDATA%\Microsoft\WinGet\Packages\SQLite.SQLite_*`.

## 7. Notes

- **SQLite** is an embedded database. The application uses the NuGet package
  `Microsoft.EntityFrameworkCore.Sqlite` (bundles the native SQLite library). No database server
  is installed or required. The SQLite CLI is only a convenience for inspecting `.db` files.
- **Angular CLI** does not need to be installed globally. Use the project-local CLI
  (`npx ng ...`, `npm run ...`) or `npx --package=@angular/cli@22.3.0 ng ...`.
- **TypeScript / RxJS** must not be installed globally; versions are pinned by the Angular project.
- **dotnet-ef** must not be installed globally; it is a local tool restored with `dotnet tool restore`.

## 8. Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| `No .NET SDKs were found` | Only runtimes are installed | Install the .NET 10 SDK |
| `A compatible .NET SDK was not found` / global.json error | SDK older than `global.json` or only 9.0/11.0 installed | Install the latest 10.0 SDK (`winget upgrade --id Microsoft.DotNet.SDK.10`) |
| `dotnet ef` - "could not execute because the specified command or file was not found" | Local tools not restored | `dotnet tool restore` in the repository root |
| `'node' is not recognized` after install | PATH not refreshed | Restart terminal or refresh `$env:Path` |
| Angular CLI: "Node.js version ... is not supported" | Unsupported Node.js | `nvm install 24; nvm use 24` or install Node.js 24 LTS |
| npm `allow-scripts` warning for `msgpackr-extract` | npm 11 blocks un-approved install scripts | Non-blocking (optional native accelerator); review with `npm approve-scripts` if desired |
| Port already in use on `dotnet run` / `ng serve` | Another process (often a previous API or `ng serve` instance) holds port 5080 / 4200 | Stop that process (`Get-NetTCPConnection -LocalPort 5080 -State Listen`, then `Stop-Process -Id <pid>`). The ports are fixed: the dev proxy targets 5080 and the API CORS policy allows only 4200, so changing them breaks the default setup |
| Scripts blocked by Execution Policy | Policy `Restricted` / `AllSigned` | `pwsh -ExecutionPolicy Bypass -File <script>` (process scope only) |

### Version conflicts

- Multiple .NET SDKs can coexist; `global.json` selects the 10.0.x SDK. Do not uninstall other SDKs/runtimes.
- With nvm-windows / fnm / Volta, never install Node.js via winget/MSI in parallel; switch versions with the manager.
- If `npm ci` fails after switching Node.js versions, delete `node_modules` in that project and run `npm ci` again.
