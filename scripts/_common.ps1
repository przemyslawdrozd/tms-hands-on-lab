# Shared helpers for the TMS developer scripts. Dot-source only:  . (Join-Path $PSScriptRoot '_common.ps1')
# Compatible with Windows PowerShell 5.1 and PowerShell 7.x.

Set-StrictMode -Version Latest

$script:RepoRoot = [System.IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$script:ApiProjectDir = Join-Path $script:RepoRoot 'src\Tms.Api'
$script:FrontendDir = Join-Path $script:RepoRoot 'frontend'
$script:SolutionFile = Join-Path $script:RepoRoot 'Tms.slnx'
$script:BackendPort = 5080
$script:FrontendPort = 4200

function Write-Section {
    param([string]$Text)
    Write-Host ''
    Write-Host "=== $Text ===" -ForegroundColor Cyan
}

function Write-Info {
    param([string]$Text)
    Write-Host $Text -ForegroundColor Gray
}

function Write-Ok {
    param([string]$Text)
    Write-Host "[OK]   $Text" -ForegroundColor Green
}

function Write-Warn {
    param([string]$Text)
    Write-Host "[WARN] $Text" -ForegroundColor Yellow
}

function Write-Fail {
    param([string]$Text)
    Write-Host "[FAIL] $Text" -ForegroundColor Red
}

# Appends Machine/User PATH entries that are missing from the current process PATH
# (tools installed after the terminal was opened). Existing entries and their order are kept.
function Update-SessionPath {
    $entries = New-Object System.Collections.Generic.List[string]
    $known = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in ($env:Path -split ';')) {
        if ([string]::IsNullOrWhiteSpace($entry)) { continue }
        $entries.Add($entry)
        [void]$known.Add($entry.Trim().TrimEnd('\'))
    }
    foreach ($scope in 'Machine', 'User') {
        $persisted = [Environment]::GetEnvironmentVariable('Path', $scope)
        if (-not $persisted) { continue }
        foreach ($entry in ($persisted -split ';')) {
            if ([string]::IsNullOrWhiteSpace($entry)) { continue }
            $expanded = [Environment]::ExpandEnvironmentVariables($entry.Trim())
            if ($known.Add($expanded.TrimEnd('\'))) {
                $entries.Add($expanded)
            }
        }
    }
    $env:Path = $entries -join ';'
}

function Get-RequiredCommand {
    param([string[]]$Names, [string]$Hint)
    foreach ($name in $Names) {
        $cmd = Get-Command $name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($cmd) { return $cmd.Source }
    }
    throw "'$($Names[0])' was not found in PATH. $Hint"
}

function Get-DotNet {
    return Get-RequiredCommand @('dotnet.exe', 'dotnet') 'Run .\scripts\setup-environment.ps1 (or install the .NET 10 SDK) and restart the terminal.'
}

function Get-Npm {
    return Get-RequiredCommand @('npm.cmd', 'npm') 'Run .\scripts\setup-environment.ps1 (or install Node.js 24 LTS) and restart the terminal.'
}

# Runs a native command in the given directory; output goes straight to the console.
# Returns nothing - read $LASTEXITCODE afterwards.
function Invoke-Native {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$ArgumentList = @(),
        [string]$WorkingDirectory = $script:RepoRoot
    )
    Write-Host ("> {0} {1}" -f (Split-Path -Leaf $FilePath), ($ArgumentList -join ' ')) -ForegroundColor DarkGray
    Push-Location -LiteralPath $WorkingDirectory
    try {
        & $FilePath @ArgumentList | Out-Host
    }
    finally {
        Pop-Location
    }
}

# Same as Invoke-Native, but throws when the exit code is not 0.
function Invoke-NativeChecked {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$ArgumentList = @(),
        [string]$WorkingDirectory = $script:RepoRoot,
        [string]$StepName
    )
    Invoke-Native -FilePath $FilePath -ArgumentList $ArgumentList -WorkingDirectory $WorkingDirectory
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        if (-not $StepName) { $StepName = "$(Split-Path -Leaf $FilePath) $($ArgumentList -join ' ')" }
        throw "$StepName failed (exit code $code)."
    }
}

function Test-PortInUse {
    param([int]$Port)
    $listeners = [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
    return @($listeners | Where-Object { $_.Port -eq $Port }).Count -gt 0
}

# Best-effort description of the process listening on a port (e.g. "dotnet (PID 1234)").
function Get-PortOwnerDescription {
    param([int]$Port)
    try {
        $conn = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction Stop | Select-Object -First 1
        $proc = Get-Process -Id $conn.OwningProcess -ErrorAction Stop
        return "$($proc.ProcessName) (PID $($proc.Id))"
    }
    catch {
        return 'unknown process'
    }
}

function Test-FrontendDependencies {
    return Test-Path -LiteralPath (Join-Path $script:FrontendDir 'node_modules')
}

function Assert-PathExists {
    param([string]$Path, [string]$Description)
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "$Description not found: $Path"
    }
}
