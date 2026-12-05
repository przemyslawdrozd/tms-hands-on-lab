#Requires -Version 5.1

<#
.SYNOPSIS
    Prepares a Windows workstation for the TMS AI Engineering Lab.

.DESCRIPTION
    1. Runs scripts/check-prerequisites.ps1.
    2. Shows recommended actions.
    3. Offers system installations via winget - each one requires explicit confirmation
       (default answer is "No"). Nothing is installed when -CheckOnly or -WhatIf is used.
    4. Restores local .NET tools (dotnet-ef) from .config/dotnet-tools.json.
    5. Re-checks each installed tool and reports when a terminal restart is required.

    Safe to run multiple times: tools that are already available and compatible are skipped.
    Does not require running the whole script as Administrator (winget/UAC elevates
    individual installers when needed). Does not change Execution Policy, Git, npm or
    NuGet configuration.

.PARAMETER CheckOnly
    Only report the state and the recommended actions.

.PARAMETER IncludeOptional
    Also offer optional tools (SQLite CLI).

.PARAMETER SkipToolRestore
    Do not run "dotnet tool restore".

.EXAMPLE
    pwsh -File .\scripts\setup-environment.ps1

.EXAMPLE
    pwsh -File .\scripts\setup-environment.ps1 -IncludeOptional

.EXAMPLE
    pwsh -File .\scripts\setup-environment.ps1 -WhatIf
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [switch]$CheckOnly,
    [switch]$IncludeOptional,
    [switch]$SkipToolRestore
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot
$CheckScript = Join-Path $PSScriptRoot 'check-prerequisites.ps1'
$restartRequired = $false

# Verified winget package ids. Versions are resolved by winget from the official source.
$SystemPackages = @(
    @{ Name = '.NET SDK'; Id = 'Microsoft.DotNet.SDK.10'; Optional = $false; Command = 'dotnet'; Reason = 'Required to build and run the C# / ASP.NET Core / EF Core projects.' },
    @{ Name = 'Git'; Id = 'Git.Git'; Optional = $false; Command = 'git'; Reason = 'Required for source control.' },
    @{ Name = 'Node.js'; Id = 'OpenJS.NodeJS.LTS'; Optional = $false; Command = 'node'; Reason = 'Required by Angular CLI and npm.' },
    @{ Name = 'SQLite CLI'; Id = 'SQLite.SQLite'; Optional = $true; Command = 'sqlite3'; Reason = 'Optional manual inspection of SQLite databases.' }
)

function Write-Section {
    param([string]$Text)
    Write-Host ''
    Write-Host "=== $Text ===" -ForegroundColor Cyan
}

function Get-Prerequisites {
    return & $CheckScript -PassThru
}

# Explicit y/N confirmation (default: No). -WhatIf never installs.
function Confirm-Action {
    param([string]$Target, [string]$Operation)
    if ($WhatIfPreference) {
        Write-Host "What if: $Operation" -ForegroundColor DarkGray
        return $false
    }
    $answer = Read-Host "Run '$Operation' for $Target? [y/N]"
    return $answer -match '^(y|yes)$'
}

# Reloads PATH for the current process only (no persistent changes).
function Update-SessionPath {
    $env:Path = @(
        [Environment]::GetEnvironmentVariable('Path', 'Machine'),
        [Environment]::GetEnvironmentVariable('Path', 'User')
    ) -join ';'
}

function Show-Results {
    param($Results)
    $Results | Format-Table Name, Kind, Installed, Required, Status -AutoSize | Out-String -Width 200 | Write-Host
}

function Get-WingetPackageVersion {
    param([string]$Id)
    $info = winget show --id $Id --exact --source winget --accept-source-agreements --disable-interactivity 2>$null
    $line = $info | Where-Object { $_ -match '^\s*Version:\s*(.+)$' } | Select-Object -First 1
    if ($line -and $line -match '^\s*Version:\s*(.+)$') { return $Matches[1].Trim() }
    return $null
}

function Test-NodeVersionCompatible {
    param([string]$Version)
    if ($Version -notmatch '^v?(\d+)\.(\d+)\.(\d+)') { return $false }
    $v = [version]("{0}.{1}.{2}" -f $Matches[1], $Matches[2], $Matches[3])
    return ($v.Major -eq 22 -and $v -ge [version]'22.22.3') -or
           ($v.Major -eq 24 -and $v -ge [version]'24.15.0') -or
           ($v -ge [version]'26.0.0')
}

function Install-SystemPackage {
    param([hashtable]$Package, $Current)

    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        Write-Warning "winget is not available. Install '$($Package.Name)' manually (see docs/development/environment-setup.md)."
        return
    }

    $available = Get-WingetPackageVersion $Package.Id
    if (-not $available) {
        Write-Warning "Could not resolve winget package '$($Package.Id)'. Skipping."
        return
    }

    if ($Package.Id -eq 'OpenJS.NodeJS.LTS' -and -not (Test-NodeVersionCompatible $available)) {
        Write-Warning "winget package $($Package.Id) provides Node.js $available which is not supported by Angular 22. Skipping."
        return
    }

    $verb = if ($Current.Status -eq 'MISSING') { 'install' } else { 'upgrade' }
    $command = "winget $verb --id $($Package.Id) --exact --source winget"

    Write-Host ''
    Write-Host "Tool             : $($Package.Name)"
    Write-Host "Detected version : $($Current.Installed)"
    Write-Host "Required version : $($Current.Required)"
    Write-Host "Package version  : $available"
    Write-Host "Reason           : $($Package.Reason)"
    Write-Host "Command          : $command"
    Write-Host 'Impact           : System/user-wide installation; may show a UAC prompt; existing versions are kept side by side where supported.'

    if (-not (Confirm-Action "$($Package.Name) $available" $command)) {
        Write-Host "Skipped $($Package.Name)." -ForegroundColor Yellow
        return
    }

    & winget $verb --id $Package.Id --exact --source winget --accept-package-agreements --accept-source-agreements
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "winget returned exit code $LASTEXITCODE for $($Package.Id)."
    }

    Update-SessionPath
    if (Get-Command $Package.Command -ErrorAction SilentlyContinue) {
        Write-Host "$($Package.Name) is now available in this session." -ForegroundColor Green
    }
    else {
        Write-Warning "$($Package.Name) was installed but '$($Package.Command)' is not yet visible. Restart the terminal."
        $script:restartRequired = $true
    }
}

# --- 1. Check -----------------------------------------------------------------
Write-Section 'Checking prerequisites'
$results = Get-Prerequisites
Show-Results $results

$actionable = @($results | Where-Object { $_.Status -ne 'READY' -and $_.Action })
if ($actionable.Count) {
    Write-Host 'Recommended actions:' -ForegroundColor Yellow
    foreach ($item in $actionable) {
        Write-Host ("  [{0}] {1}: {2}" -f $item.Kind, $item.Name, $item.Action)
    }
}

if ($CheckOnly) {
    return
}

# --- 2. System installations (each requires confirmation) ---------------------
Write-Section 'System installations'
$nodeManager = $results | Where-Object { $_.Name -eq 'Node version manager' }
$offered = 0
foreach ($package in $SystemPackages) {
    if ($package.Optional -and -not $IncludeOptional) { continue }

    $current = $results | Where-Object { $_.Name -eq $package.Name } | Select-Object -First 1
    if (-not $current -or $current.Status -eq 'READY') {
        continue
    }
    if ($current.Status -eq 'RESTART REQUIRED') {
        Write-Host "$($package.Name): already installed, restart the terminal. $($current.Action)" -ForegroundColor Yellow
        $restartRequired = $true
        continue
    }
    if ($package.Name -eq 'Node.js' -and $nodeManager) {
        Write-Host "Node.js is managed by '$($nodeManager.Installed)'. Use it instead of winget, e.g.: nvm install 24 ; nvm use 24" -ForegroundColor Yellow
        continue
    }

    $offered++
    Install-SystemPackage -Package $package -Current $current
}
if (-not $offered) {
    Write-Host 'No system installation needed.' -ForegroundColor Green
}

# --- 3. Local .NET tools --------------------------------------------------------
if (-not $SkipToolRestore) {
    Write-Section 'Restoring local .NET tools'
    if (Get-Command dotnet -ErrorAction SilentlyContinue) {
        Push-Location $RepoRoot
        try {
            if (-not $WhatIfPreference) {
                dotnet tool restore
                if ($LASTEXITCODE -ne 0) { Write-Warning 'dotnet tool restore failed.' }
            }
        }
        finally {
            Pop-Location
        }
    }
    else {
        Write-Warning 'dotnet is not available - skipping local tool restore.'
    }
}

# --- 4. Final verification ----------------------------------------------------
Write-Section 'Final verification'
$final = Get-Prerequisites
Show-Results $final

$failedRequired = @($final | Where-Object { $_.Kind -eq 'Required' -and $_.Status -notin @('READY', 'UPDATE RECOMMENDED') })
if ($restartRequired -or @($final | Where-Object { $_.Status -eq 'RESTART REQUIRED' }).Count) {
    Write-Host 'Restart the terminal (and the Copilot CLI session), then run: pwsh -File .\scripts\check-prerequisites.ps1' -ForegroundColor Yellow
}
if ($failedRequired.Count) {
    Write-Host "NOT READY: $(($failedRequired | ForEach-Object Name) -join ', ')" -ForegroundColor Red
    exit 1
}
Write-Host 'READY - environment prerequisites satisfied.' -ForegroundColor Green
exit 0
