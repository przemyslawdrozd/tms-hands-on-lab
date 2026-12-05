#Requires -Version 5.1

<#
.SYNOPSIS
    Starts the Angular development server on http://localhost:4200.

.DESCRIPTION
    Runs "npm start" (ng serve) in frontend\ in the foreground. Runs "npm ci" first when
    frontend\node_modules is missing.

    The frontend proxies /api and /health to the backend on http://localhost:5080, so start the API
    as well (.\scripts\start-backend.ps1 in a separate terminal). Press Ctrl+C to stop.

    Exit codes: 0 = dev server stopped normally, non-zero = failure.

.PARAMETER Help
    Show this help and exit.

.EXAMPLE
    .\scripts\start-frontend.ps1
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
    $npm = Get-Npm
    Assert-PathExists (Join-Path $FrontendDir 'package.json') 'frontend\package.json'

    if (-not (Test-FrontendDependencies)) {
        Write-Section 'frontend\node_modules is missing - running npm ci'
        Invoke-NativeChecked -FilePath $npm -ArgumentList @('ci') -WorkingDirectory $FrontendDir -StepName 'npm ci'
        Write-Ok 'Frontend packages installed.'
    }

    if (Test-PortInUse $FrontendPort) {
        Write-Warn "Port $FrontendPort is already in use by $(Get-PortOwnerDescription $FrontendPort). The dev server may fail or ask for another port."
    }
    if (-not (Test-PortInUse $BackendPort)) {
        Write-Warn "The backend is not listening on http://localhost:$BackendPort. API calls will fail until you run .\scripts\start-backend.ps1 (separate terminal)."
    }
}
catch {
    Write-Fail $_.Exception.Message
    exit 1
}

Write-Section "Starting Angular dev server on http://localhost:$FrontendPort (Ctrl+C to stop)"
Write-Info "Requires the backend on http://localhost:$BackendPort (/api and /health are proxied)."

Push-Location -LiteralPath $FrontendDir
try {
    & $npm start
    $exitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}

if ($exitCode -ne 0) {
    Write-Fail "The dev server exited with code $exitCode."
}
exit $exitCode
