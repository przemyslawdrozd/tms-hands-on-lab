#Requires -Version 5.1

<#
.SYNOPSIS
    Deletes the local TMS SQLite database and re-creates it with seed data.

.DESCRIPTION
    Deletes ONLY these files (when present):
      src\Tms.Api\App_Data\tms-lab.db
      src\Tms.Api\App_Data\tms-lab.db-wal
      src\Tms.Api\App_Data\tms-lab.db-shm
      src\Tms.Api\App_Data\tms-lab.db-journal
    Every resolved full path is validated to be inside src\Tms.Api\App_Data before deletion.
    Then runs "dotnet run --project src\Tms.Api -- --init-db" (migrate + seed, then exit).

    Safety:
      - requires -Force or typing RESET at the confirmation prompt;
      - refuses to run while something listens on port 5080 (the API may hold the database file open);
      - supports -WhatIf (shows what would be deleted, changes nothing).

    Exit codes: 0 = success (or -WhatIf / nothing to do), 1 = refused, cancelled or failed.

.PARAMETER Force
    Skip the typed "RESET" confirmation.

.PARAMETER Help
    Show this help and exit.

.EXAMPLE
    .\scripts\reset-database.ps1

.EXAMPLE
    .\scripts\reset-database.ps1 -Force

.EXAMPLE
    .\scripts\reset-database.ps1 -WhatIf
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [switch]$Force,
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

$DatabaseFileName = 'tms-lab.db'
$AppDataDir = [System.IO.Path]::GetFullPath((Join-Path $ApiProjectDir 'App_Data'))

# Returns the full path only if it is a direct child of App_Data with an allowed file name.
function Get-ValidatedDatabaseFile {
    param([string]$FileName)
    $allowed = @('', '-wal', '-shm', '-journal') | ForEach-Object { "$DatabaseFileName$_" }
    if ($allowed -notcontains $FileName) {
        throw "Refusing to touch unexpected file name '$FileName'."
    }
    $fullPath = [System.IO.Path]::GetFullPath((Join-Path $AppDataDir $FileName))
    $parent = [System.IO.Path]::GetDirectoryName($fullPath).TrimEnd('\')
    if (-not [string]::Equals($parent, $AppDataDir.TrimEnd('\'), [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to delete '$fullPath': it is not inside '$AppDataDir'."
    }
    return $fullPath
}

$isWhatIf = [bool]$WhatIfPreference

try {
    Write-Section 'Reset TMS database'
    Write-Info "Database folder: $AppDataDir"

    if (Test-Path -LiteralPath $AppDataDir) {
        $dirItem = Get-Item -LiteralPath $AppDataDir -Force
        if ($dirItem.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
            throw "Refusing to work with '$AppDataDir': it is a symbolic link / junction."
        }
    }

    $targets = @(
        foreach ($suffix in '', '-wal', '-shm', '-journal') {
            $path = Get-ValidatedDatabaseFile "$DatabaseFileName$suffix"
            if (Test-Path -LiteralPath $path -PathType Leaf) { $path }
        }
    )

    if ($targets.Count) {
        Write-Info 'Files to delete:'
        $targets | ForEach-Object { Write-Host "  $_" }
    }
    else {
        Write-Info 'No database files found - only the re-initialization will run.'
    }

    if (Test-PortInUse $BackendPort) {
        $owner = Get-PortOwnerDescription $BackendPort
        if ($isWhatIf) {
            Write-Warn "Port $BackendPort is in use by $owner - a real run would be refused. Stop the API first."
        }
        else {
            throw "Port $BackendPort is in use by $owner. The API may hold the database file open - stop it (Ctrl+C in its terminal) and try again."
        }
    }

    if (-not $isWhatIf -and -not $Force) {
        Write-Host ''
        Write-Host 'This permanently deletes all local TMS data and re-seeds the database.' -ForegroundColor Yellow
        $answer = $null
        try {
            $answer = Read-Host 'Type RESET to continue'
        }
        catch {
            throw 'No interactive confirmation possible. Re-run with -Force.'
        }
        if ($answer -cne 'RESET') {
            Write-Warn 'Cancelled - nothing was changed.'
            exit 1
        }
    }

    foreach ($path in $targets) {
        # Re-validate right before deletion.
        $validated = Get-ValidatedDatabaseFile ([System.IO.Path]::GetFileName($path))
        if ($PSCmdlet.ShouldProcess($validated, 'Delete database file')) {
            Remove-Item -LiteralPath $validated -Force
            Write-Ok "Deleted $validated"
        }
    }

    if ($isWhatIf) {
        Write-Host "What if: Performing the operation `"Initialize database (migrate + seed)`" on target `"dotnet run --project $ApiProjectDir -- --init-db`"."
    }
    else {
        $dotnet = Get-DotNet
        Assert-PathExists $ApiProjectDir 'API project'
        Write-Section 'Initializing database (migrate + seed)'
        # Run from the API project directory so the relative App_Data path resolves to src\Tms.Api\App_Data.
        Invoke-NativeChecked -FilePath $dotnet -ArgumentList @('run', '--project', $ApiProjectDir, '--', '--init-db') `
            -WorkingDirectory $ApiProjectDir -StepName 'Database initialization (--init-db)'
    }
}
catch {
    Write-Fail $_.Exception.Message
    exit 1
}

Write-Host ''
if ($isWhatIf) {
    Write-Host 'WHATIF - nothing was changed.' -ForegroundColor Cyan
}
else {
    Write-Host "DATABASE RESET COMPLETE: $(Join-Path $AppDataDir $DatabaseFileName)" -ForegroundColor Green
}
exit 0
