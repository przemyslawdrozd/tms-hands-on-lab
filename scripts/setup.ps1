#Requires -Version 5.1

<#
.SYNOPSIS
    Prepares the TMS AI Engineering Lab repository for development (Phase 1).

.DESCRIPTION
    1. Runs scripts\check-prerequisites.ps1 and stops if a required tool is missing.
    2. dotnet tool restore        (local tools, e.g. dotnet-ef)
    3. dotnet restore Tms.slnx    (NuGet packages)
    4. npm ci                     (in frontend\)
    5. dotnet run --project src\Tms.Api -- --init-db   (migrate + seed src\Tms.Api\App_Data\tms-lab.db, then exit)

    Never installs system tools (.NET SDK, Node.js, Git). Use .\scripts\setup-environment.ps1 for that.
    Safe to run multiple times (database seeding is idempotent).

    Exit codes: 0 = success, 1 = a prerequisite or a setup step failed.

.PARAMETER SkipFrontend
    Skip "npm ci" and do not require Node.js / npm.

.PARAMETER SkipDatabase
    Skip the database initialization (--init-db).

.PARAMETER Help
    Show this help and exit.

.EXAMPLE
    .\scripts\setup.ps1

.EXAMPLE
    .\scripts\setup.ps1 -SkipFrontend -SkipDatabase
#>
[CmdletBinding()]
param(
    [switch]$SkipFrontend,
    [switch]$SkipDatabase,
    [switch]$Help
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($Help) {
    Get-Help -Name $PSCommandPath -Detailed
    exit 0
}

. (Join-Path $PSScriptRoot '_common.ps1')
Update-SessionPath

$stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
try {
    # --- 1. Prerequisites ------------------------------------------------------
    Write-Section 'Checking prerequisites'
    $results = @(& (Join-Path $PSScriptRoot 'check-prerequisites.ps1') -PassThru)
    $results | Format-Table Name, Kind, Installed, Required, Status -AutoSize | Out-String -Width 200 | Write-Host

    # dotnet-ef is restored by this script; Node.js/npm are not needed with -SkipFrontend.
    $notBlocking = @('dotnet-ef (local)')
    if ($SkipFrontend) { $notBlocking += 'Node.js', 'npm' }
    $failed = @($results | Where-Object {
            $_.Kind -eq 'Required' -and $_.Status -notin @('READY', 'UPDATE RECOMMENDED') -and $_.Name -notin $notBlocking
        })
    if ($failed.Count) {
        foreach ($item in $failed) {
            Write-Fail ("{0}: {1}. {2}" -f $item.Name, $item.Status, $item.Action)
        }
        Write-Host ''
        Write-Host 'Install the missing tools with: .\scripts\setup-environment.ps1  (then restart the terminal)' -ForegroundColor Yellow
        throw 'Required prerequisites are missing or incompatible.'
    }
    Write-Ok 'Required prerequisites are available.'

    $dotnet = Get-DotNet
    Assert-PathExists $SolutionFile 'Solution file'

    # --- 2. Local .NET tools ---------------------------------------------------
    Write-Section 'Restoring local .NET tools'
    Invoke-NativeChecked -FilePath $dotnet -ArgumentList @('tool', 'restore') -StepName 'dotnet tool restore'
    Write-Ok 'Local .NET tools restored.'

    # --- 3. NuGet packages -----------------------------------------------------
    Write-Section 'Restoring NuGet packages'
    Invoke-NativeChecked -FilePath $dotnet -ArgumentList @('restore', $SolutionFile) -StepName 'dotnet restore'
    Write-Ok 'NuGet packages restored.'

    # --- 4. Frontend packages --------------------------------------------------
    if ($SkipFrontend) {
        Write-Section 'Frontend packages'
        Write-Warn 'Skipped (-SkipFrontend).'
    }
    else {
        Write-Section 'Installing frontend packages (npm ci)'
        Assert-PathExists (Join-Path $FrontendDir 'package-lock.json') 'frontend\package-lock.json'
        $npm = Get-Npm
        Invoke-NativeChecked -FilePath $npm -ArgumentList @('ci') -WorkingDirectory $FrontendDir -StepName 'npm ci'
        Write-Ok 'Frontend packages installed.'
    }

    # --- 5. Database -----------------------------------------------------------
    if ($SkipDatabase) {
        Write-Section 'Database'
        Write-Warn 'Skipped (-SkipDatabase).'
    }
    else {
        Write-Section 'Initializing database (migrate + seed)'
        Assert-PathExists $ApiProjectDir 'API project'
        # Run from the API project directory so the relative App_Data path resolves to src\Tms.Api\App_Data.
        Invoke-NativeChecked -FilePath $dotnet -ArgumentList @('run', '--project', $ApiProjectDir, '--', '--init-db') `
            -WorkingDirectory $ApiProjectDir -StepName 'Database initialization (--init-db)'
        Write-Ok "Database ready: $(Join-Path $ApiProjectDir 'App_Data\tms-lab.db')"
    }
}
catch {
    Write-Host ''
    Write-Fail $_.Exception.Message
    Write-Host "SETUP FAILED after $([int]$stopwatch.Elapsed.TotalSeconds)s." -ForegroundColor Red
    exit 1
}

Write-Host ''
Write-Host "SETUP COMPLETE in $([int]$stopwatch.Elapsed.TotalSeconds)s." -ForegroundColor Green
Write-Host 'Next steps:' -ForegroundColor Cyan
Write-Host '  .\scripts\start-backend.ps1    # API on http://localhost:5080'
Write-Host '  .\scripts\start-frontend.ps1   # UI  on http://localhost:4200 (separate terminal)'
Write-Host '  .\scripts\run-tests.ps1'
exit 0
