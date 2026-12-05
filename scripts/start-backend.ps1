#Requires -Version 5.1

<#
.SYNOPSIS
    Starts the TMS API (ASP.NET Core) on http://localhost:5080.

.DESCRIPTION
    Runs "dotnet run --project src\Tms.Api --launch-profile http" in the foreground.
    The database (src\Tms.Api\App_Data\tms-lab.db) is migrated and seeded on startup.
    Press Ctrl+C to stop the API.

    Useful URLs (Development):
      http://localhost:5080/health
      http://localhost:5080/openapi/v1.json

    Exit codes: 0 = API stopped normally, non-zero = startup/build failure.

.PARAMETER Help
    Show this help and exit.

.EXAMPLE
    .\scripts\start-backend.ps1
#>
[CmdletBinding()]
param(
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

try {
    $dotnet = Get-DotNet
    Assert-PathExists $ApiProjectDir 'API project'

    if (Test-PortInUse $BackendPort) {
        Write-Warn "Port $BackendPort is already in use by $(Get-PortOwnerDescription $BackendPort)."
        Write-Warn 'The API is probably already running, or another application uses the port. Startup will likely fail.'
    }
}
catch {
    Write-Fail $_.Exception.Message
    exit 1
}

Write-Section "Starting TMS API on http://localhost:$BackendPort (Ctrl+C to stop)"
Write-Info "Health: http://localhost:$BackendPort/health   OpenAPI: http://localhost:$BackendPort/openapi/v1.json"

# Run from the API project directory so the relative App_Data path resolves to src\Tms.Api\App_Data.
Push-Location -LiteralPath $ApiProjectDir
try {
    & $dotnet run --project $ApiProjectDir --launch-profile http
    $exitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}

if ($exitCode -ne 0) {
    Write-Fail "The API exited with code $exitCode."
}
exit $exitCode
