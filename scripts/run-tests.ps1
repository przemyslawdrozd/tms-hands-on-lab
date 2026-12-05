#Requires -Version 5.1

<#
.SYNOPSIS
    Runs the backend (.NET) and frontend (Angular) test suites.

.DESCRIPTION
    Backend : dotnet test Tms.slnx   (unit + integration tests; integration tests use an isolated temp SQLite DB)
    Frontend: npm run test:ci        if frontend\package.json defines a "test:ci" script,
              otherwise npm run test -- --watch=false
              (npm ci is run first when frontend\node_modules is missing)

    Prints a summary table. All selected suites are run even if one fails.

    Exit codes: 0 = all selected suites passed, 1 = at least one suite failed or could not run.

.PARAMETER BackendOnly
    Run only the .NET tests.

.PARAMETER FrontendOnly
    Run only the Angular tests.

.PARAMETER Help
    Show this help and exit.

.EXAMPLE
    .\scripts\run-tests.ps1

.EXAMPLE
    .\scripts\run-tests.ps1 -BackendOnly
#>
[CmdletBinding()]
param(
    [switch]$BackendOnly,
    [switch]$FrontendOnly,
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

if ($BackendOnly -and $FrontendOnly) {
    Write-Fail '-BackendOnly and -FrontendOnly cannot be used together.'
    exit 1
}

$summary = New-Object System.Collections.Generic.List[object]

function Invoke-Suite {
    param([string]$Name, [scriptblock]$Body)
    Write-Section "Running $Name tests"
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $result = 'PASSED'
    $detail = ''
    try {
        & $Body
    }
    catch {
        $result = 'FAILED'
        $detail = $_.Exception.Message
        Write-Fail $detail
    }
    $sw.Stop()
    $summary.Add([pscustomobject]@{
            Suite    = $Name
            Result   = $result
            Duration = ('{0:N1}s' -f $sw.Elapsed.TotalSeconds)
            Detail   = $detail
        })
}

if (-not $FrontendOnly) {
    Invoke-Suite 'Backend (.NET)' {
        $dotnet = Get-DotNet
        Assert-PathExists $SolutionFile 'Solution file'
        Invoke-NativeChecked -FilePath $dotnet -ArgumentList @('test', $SolutionFile) -StepName 'dotnet test'
    }
}

if (-not $BackendOnly) {
    Invoke-Suite 'Frontend (Angular)' {
        $npm = Get-Npm
        $packageJsonPath = Join-Path $FrontendDir 'package.json'
        Assert-PathExists $packageJsonPath 'frontend\package.json'
        if (-not (Test-FrontendDependencies)) {
            Write-Warn 'frontend\node_modules is missing - running npm ci first.'
            Invoke-NativeChecked -FilePath $npm -ArgumentList @('ci') -WorkingDirectory $FrontendDir -StepName 'npm ci'
        }
        $packageJson = Get-Content -LiteralPath $packageJsonPath -Raw | ConvertFrom-Json
        $hasTestCi = $false
        if ($packageJson.PSObject.Properties['scripts']) {
            $hasTestCi = [bool]$packageJson.scripts.PSObject.Properties['test:ci']
        }
        $npmArgs = if ($hasTestCi) { @('run', 'test:ci') } else { @('run', 'test', '--', '--watch=false') }
        Invoke-NativeChecked -FilePath $npm -ArgumentList $npmArgs -WorkingDirectory $FrontendDir -StepName "npm $($npmArgs -join ' ')"
    }
}

Write-Section 'Test summary'
foreach ($row in $summary) {
    $color = if ($row.Result -eq 'PASSED') { 'Green' } else { 'Red' }
    Write-Host ('  {0,-22} {1,-7} {2,8}' -f $row.Suite, $row.Result, $row.Duration) -ForegroundColor $color
}
Write-Host ''

$failedSuites = @($summary | Where-Object { $_.Result -ne 'PASSED' })
if ($failedSuites.Count) {
    Write-Host "TESTS FAILED: $(($failedSuites | ForEach-Object Suite) -join ', ')" -ForegroundColor Red
    exit 1
}
Write-Host 'ALL TESTS PASSED' -ForegroundColor Green
exit 0
