#Requires -Version 5.1

<#
.SYNOPSIS
    Checks the prerequisites for the TMS AI Engineering Lab on Windows.

.DESCRIPTION
    Read-only check. Detects required and optional tools, prints detected versions,
    validates compatibility and reports missing items. It never installs anything
    and never modifies persistent environment settings.

    Exit codes:
      0 - all required prerequisites are READY
      1 - at least one required prerequisite is MISSING / INCOMPATIBLE / RESTART REQUIRED

.PARAMETER PassThru
    Return result objects instead of setting the process exit code
    (used by setup-environment.ps1).

.EXAMPLE
    pwsh -File .\scripts\check-prerequisites.ps1
#>
[CmdletBinding()]
param(
    [switch]$PassThru
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot

# Keep in sync with docs/development/technology-versions.md
$Requirements = @{
    DotNetSdkMajorMinor = '10.0'
    DotNetSdkMinimum    = '10.0.404'
    AspNetCoreMajor     = 10
    # Angular 22.x: Node ^22.22.3 || ^24.15.0 || >=26.0.0
    NodeRanges          = @(
        @{ Major = 22; Min = '22.22.3' },
        @{ Major = 24; Min = '24.15.0' }
    )
    NodeMinUnbounded    = '26.0.0'
    NpmMinimum          = '8.0.0'
    GitMinimum          = '2.40.0'
    DotNetEfVersion     = '10.0.15'
}

$globalJsonPath = Join-Path $RepoRoot 'global.json'
if (Test-Path $globalJsonPath) {
    $globalJson = Get-Content $globalJsonPath -Raw | ConvertFrom-Json
    $Requirements.DotNetSdkMinimum = $globalJson.sdk.version
}

$results = New-Object System.Collections.Generic.List[object]

function Add-Result {
    param(
        [string]$Name,
        [ValidateSet('Required', 'Optional', 'Info')][string]$Kind,
        [string]$Installed,
        [string]$Required,
        [ValidateSet('READY', 'MISSING', 'INCOMPATIBLE', 'UPDATE RECOMMENDED', 'OPTIONAL', 'RESTART REQUIRED', 'NOT VERIFIED')][string]$Status,
        [string]$Action = ''
    )
    $results.Add([pscustomobject]@{
            Name      = $Name
            Kind      = $Kind
            Installed = $Installed
            Required  = $Required
            Status    = $Status
            Action    = $Action
        })
}

function ConvertTo-Version {
    param([string]$Text)
    if ($Text -match '(\d+)\.(\d+)\.(\d+)') {
        return [version]("{0}.{1}.{2}" -f $Matches[1], $Matches[2], $Matches[3])
    }
    if ($Text -match '(\d+)\.(\d+)') {
        return [version]("{0}.{1}.0" -f $Matches[1], $Matches[2])
    }
    return $null
}

function Get-Tool {
    param([string]$Name)
    return Get-Command $Name -CommandType Application, ExternalScript -ErrorAction SilentlyContinue | Select-Object -First 1
}

function Invoke-Quiet {
    param([string]$File, [string[]]$Arguments)
    try {
        $output = & $File @Arguments 2>$null
        if ($LASTEXITCODE -ne 0) { return $null }
        return ($output | Out-String).Trim()
    }
    catch {
        return $null
    }
}

# Detects tools installed on disk but not visible in PATH of the current session.
function Find-OffPath {
    param([string[]]$Candidates)
    foreach ($candidate in $Candidates) {
        $expanded = [Environment]::ExpandEnvironmentVariables($candidate)
        $match = Get-Item -Path $expanded -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($match) { return $match.FullName }
    }
    return $null
}

function Get-PersistedPathContains {
    param([string]$Directory)
    $persisted = @(
        [Environment]::GetEnvironmentVariable('Path', 'Machine'),
        [Environment]::GetEnvironmentVariable('Path', 'User')
    ) -join ';'
    return ($persisted -split ';' | Where-Object { $_ } | ForEach-Object { $_.TrimEnd('\') }) -contains $Directory.TrimEnd('\')
}

function Add-OffPathResult {
    param([string]$Name, [string]$Kind, [string]$Required, [string[]]$Candidates, [string]$MissingAction)
    $found = Find-OffPath $Candidates
    if ($found) {
        $dir = Split-Path -Parent $found
        $hint = if (Get-PersistedPathContains $dir) {
            "Installed at $found. Restart the terminal (PATH already updated)."
        }
        else {
            "Installed at $found but its folder is not in PATH. Add '$dir' to the user PATH."
        }
        Add-Result $Name $Kind 'installed (not in PATH)' $Required 'RESTART REQUIRED' $hint
    }
    elseif ($Kind -eq 'Required') {
        Add-Result $Name $Kind '-' $Required 'MISSING' $MissingAction
    }
    else {
        Add-Result $Name $Kind '-' $Required 'OPTIONAL' $MissingAction
    }
}

# --- Operating system & shell -------------------------------------------------
$arch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
$os = [Environment]::OSVersion.Version
$osText = "Windows $($os.Major).$($os.Minor) build $($os.Build) ($arch)"
if ($os.Build -ge 17763 -and ($arch -eq 'X64' -or $arch -eq 'Arm64')) {
    Add-Result 'Windows' 'Required' $osText 'Windows 10 1809+ / 11, x64 or ARM64' 'READY'
}
else {
    Add-Result 'Windows' 'Required' $osText 'Windows 10 1809+ / 11, x64 or ARM64' 'INCOMPATIBLE' 'Use a supported Windows version.'
}

$psVersion = $PSVersionTable.PSVersion
if ($psVersion.Major -ge 7) {
    Add-Result 'PowerShell' 'Required' $psVersion.ToString() '5.1+ (7.x recommended)' 'READY'
}
else {
    Add-Result 'PowerShell' 'Required' $psVersion.ToString() '5.1+ (7.x recommended)' 'UPDATE RECOMMENDED' 'winget install --id Microsoft.PowerShell --exact --source winget'
}

# --- winget ---------------------------------------------------------------------
$winget = Get-Tool 'winget'
if ($winget) {
    $v = Invoke-Quiet $winget.Source @('--version')
    Add-Result 'winget' 'Optional' $v 'any (used for system installs)' 'READY'
}
else {
    Add-Result 'winget' 'Optional' '-' 'any (used for system installs)' 'OPTIONAL' 'Install "App Installer" from Microsoft Store.'
}

# --- Git ----------------------------------------------------------------------
$git = Get-Tool 'git'
if ($git) {
    $text = Invoke-Quiet $git.Source @('--version')
    $v = ConvertTo-Version $text
    if ($v -and $v -ge [version]$Requirements.GitMinimum) {
        Add-Result 'Git' 'Required' $v.ToString() ">= $($Requirements.GitMinimum)" 'READY'
    }
    else {
        Add-Result 'Git' 'Required' "$text" ">= $($Requirements.GitMinimum)" 'UPDATE RECOMMENDED' 'winget upgrade --id Git.Git --exact --source winget'
    }
}
else {
    Add-OffPathResult 'Git' 'Required' ">= $($Requirements.GitMinimum)" @('%ProgramFiles%\Git\cmd\git.exe', '%LOCALAPPDATA%\Programs\Git\cmd\git.exe') 'winget install --id Git.Git --exact --source winget'
}

# --- .NET SDK / runtimes ------------------------------------------------------
$dotnet = Get-Tool 'dotnet'
$dotnetSdkReady = $false
if ($dotnet) {
    $sdkList = Invoke-Quiet $dotnet.Source @('--list-sdks')
    $sdks = @()
    if ($sdkList) {
        $sdks = @($sdkList -split "`r?`n" | ForEach-Object { ConvertTo-Version $_ } | Where-Object { $_ })
    }
    $sdk10 = @($sdks | Where-Object { "$($_.Major).$($_.Minor)" -eq $Requirements.DotNetSdkMajorMinor } | Sort-Object -Descending)
    $minimum = [version]$Requirements.DotNetSdkMinimum
    # global.json rollForward=latestFeature: any 10.0.x SDK with the same or higher feature band/patch.
    $compatible = @($sdk10 | Where-Object { $_ -ge $minimum })
    $installedText = if ($sdks.Count) { ($sdks | ForEach-Object { $_.ToString() }) -join ', ' } else { 'none (runtime only)' }
    if ($compatible.Count) {
        Add-Result '.NET SDK' 'Required' $installedText ">= $minimum, < 10.1 (global.json)" 'READY'
        $dotnetSdkReady = $true
    }
    elseif ($sdk10.Count) {
        Add-Result '.NET SDK' 'Required' $installedText ">= $minimum, < 10.1 (global.json)" 'INCOMPATIBLE' 'winget upgrade --id Microsoft.DotNet.SDK.10 --exact --source winget'
    }
    else {
        Add-Result '.NET SDK' 'Required' $installedText ">= $minimum, < 10.1 (global.json)" 'MISSING' 'winget install --id Microsoft.DotNet.SDK.10 --exact --source winget'
    }

    $runtimeList = Invoke-Quiet $dotnet.Source @('--list-runtimes')
    $aspnet = @()
    if ($runtimeList) {
        $aspnet = @($runtimeList -split "`r?`n" | Where-Object { $_ -like 'Microsoft.AspNetCore.App *' } |
            ForEach-Object { ConvertTo-Version $_ } | Where-Object { $_ -and $_.Major -eq $Requirements.AspNetCoreMajor } | Sort-Object -Descending)
    }
    if ($aspnet.Count) {
        Add-Result 'ASP.NET Core Runtime' 'Required' $aspnet[0].ToString() "$($Requirements.AspNetCoreMajor).0.x" 'READY'
    }
    else {
        Add-Result 'ASP.NET Core Runtime' 'Required' '-' "$($Requirements.AspNetCoreMajor).0.x" 'MISSING' 'Installed together with the .NET 10 SDK.'
    }
}
else {
    Add-OffPathResult '.NET SDK' 'Required' ">= $($Requirements.DotNetSdkMinimum), < 10.1" @('%ProgramFiles%\dotnet\dotnet.exe') 'winget install --id Microsoft.DotNet.SDK.10 --exact --source winget'
}

# --- dotnet-ef (local tool) ---------------------------------------------------
$manifest = Join-Path $RepoRoot '.config\dotnet-tools.json'
if (-not (Test-Path $manifest)) {
    Add-Result 'dotnet-ef (local)' 'Required' '-' $Requirements.DotNetEfVersion 'MISSING' 'Local tool manifest .config/dotnet-tools.json not found.'
}
elseif (-not $dotnetSdkReady) {
    Add-Result 'dotnet-ef (local)' 'Required' 'not checked' $Requirements.DotNetEfVersion 'NOT VERIFIED' 'Install the .NET SDK first, then run: dotnet tool restore'
}
else {
    Push-Location $RepoRoot
    try {
        $efText = Invoke-Quiet $dotnet.Source @('tool', 'run', 'dotnet-ef', '--', '--version')
    }
    finally {
        Pop-Location
    }
    $efVersion = if ($efText) { ConvertTo-Version (($efText -split "`r?`n")[-1]) } else { $null }
    if ($efVersion -and $efVersion.ToString() -eq $Requirements.DotNetEfVersion) {
        Add-Result 'dotnet-ef (local)' 'Required' $efVersion.ToString() $Requirements.DotNetEfVersion 'READY'
    }
    else {
        Add-Result 'dotnet-ef (local)' 'Required' 'not restored' $Requirements.DotNetEfVersion 'MISSING' 'dotnet tool restore'
    }
}

# --- Node.js / npm ------------------------------------------------------------
$nodeRequiredText = '^22.22.3 || ^24.15.0 || >=26.0.0 (Angular 22)'
$node = Get-Tool 'node'
if ($node) {
    $nodeVersion = ConvertTo-Version (Invoke-Quiet $node.Source @('--version'))
    $nodeOk = $false
    if ($nodeVersion) {
        foreach ($range in $Requirements.NodeRanges) {
            if ($nodeVersion.Major -eq $range.Major -and $nodeVersion -ge [version]$range.Min) { $nodeOk = $true }
        }
        if ($nodeVersion -ge [version]$Requirements.NodeMinUnbounded) { $nodeOk = $true }
    }
    if ($nodeOk) {
        Add-Result 'Node.js' 'Required' $nodeVersion.ToString() $nodeRequiredText 'READY'
    }
    else {
        Add-Result 'Node.js' 'Required' "$nodeVersion" $nodeRequiredText 'INCOMPATIBLE' 'Install Node.js 24 LTS (nvm install 24 / winget OpenJS.NodeJS.LTS).'
    }
}
else {
    Add-OffPathResult 'Node.js' 'Required' $nodeRequiredText @('%ProgramFiles%\nodejs\node.exe', 'C:\nvm4w\nodejs\node.exe') 'winget install --id OpenJS.NodeJS.LTS --exact --source winget'
}

$npm = Get-Tool 'npm'
if ($npm) {
    $npmVersion = ConvertTo-Version (Invoke-Quiet $npm.Source @('--version'))
    if ($npmVersion -and $npmVersion -ge [version]$Requirements.NpmMinimum) {
        Add-Result 'npm' 'Required' $npmVersion.ToString() ">= $($Requirements.NpmMinimum)" 'READY'
    }
    else {
        Add-Result 'npm' 'Required' "$npmVersion" ">= $($Requirements.NpmMinimum)" 'INCOMPATIBLE' 'Update Node.js (npm is bundled with Node.js).'
    }
}
else {
    Add-Result 'npm' 'Required' '-' ">= $($Requirements.NpmMinimum)" 'MISSING' 'Bundled with Node.js.'
}

$nodeManagers = @()
foreach ($manager in 'nvm', 'fnm', 'volta') {
    if (Get-Tool $manager) { $nodeManagers += $manager }
}
if ($nodeManagers.Count) {
    Add-Result 'Node version manager' 'Info' ($nodeManagers -join ', ') '-' 'READY' 'Install/switch Node.js through the version manager, not winget.'
}

# --- Optional tools -----------------------------------------------------------
$sqlite = Get-Tool 'sqlite3'
if ($sqlite) {
    $v = ConvertTo-Version (Invoke-Quiet $sqlite.Source @('--version'))
    Add-Result 'SQLite CLI' 'Optional' "$v" 'any (manual DB inspection)' 'READY'
}
else {
    Add-OffPathResult 'SQLite CLI' 'Optional' 'any (manual DB inspection)' @('%LOCALAPPDATA%\Microsoft\WinGet\Links\sqlite3.exe', '%LOCALAPPDATA%\Microsoft\WinGet\Packages\SQLite.SQLite_*\sqlite3.exe') 'winget install --id SQLite.SQLite --exact --source winget'
}

$copilot = Get-Tool 'copilot'
if ($copilot) {
    $v = ConvertTo-Version (Invoke-Quiet $copilot.Source @('--version'))
    Add-Result 'GitHub Copilot CLI' 'Optional' "$v" 'any' 'READY'
}
else {
    Add-Result 'GitHub Copilot CLI' 'Optional' '-' 'any' 'OPTIONAL' 'winget install --id GitHub.Copilot --exact --source winget'
}

$code = Get-Tool 'code'
if ($code) {
    $v = ConvertTo-Version (Invoke-Quiet $code.Source @('--version'))
    Add-Result 'Visual Studio Code' 'Optional' "$v" 'any' 'READY'
}
else {
    Add-Result 'Visual Studio Code' 'Optional' '-' 'any' 'OPTIONAL' 'winget install --id Microsoft.VisualStudioCode --exact --source winget'
}

if (Get-Tool 'ng') {
    Add-Result 'Angular CLI (global)' 'Info' 'installed' 'not required' 'READY' 'Not used. The project uses the local Angular CLI (npx ng).'
}

# --- Output -------------------------------------------------------------------
if ($PassThru) {
    return $results
}

$results | Format-Table Name, Kind, Installed, Required, Status -AutoSize | Out-String -Width 200 | Write-Host

$failedRequired = @($results | Where-Object { $_.Kind -eq 'Required' -and $_.Status -notin @('READY', 'UPDATE RECOMMENDED') })
$actions = @($results | Where-Object { $_.Status -ne 'READY' -and $_.Action })
if ($actions.Count) {
    Write-Host 'Recommended actions:' -ForegroundColor Yellow
    foreach ($item in $actions) {
        Write-Host ("  [{0}] {1}: {2}" -f $item.Kind, $item.Name, $item.Action)
    }
    Write-Host ''
}

if ($failedRequired.Count) {
    Write-Host "NOT READY - missing or incompatible required prerequisites: $(($failedRequired | ForEach-Object Name) -join ', ')" -ForegroundColor Red
    exit 1
}

Write-Host 'READY - all required prerequisites are available.' -ForegroundColor Green
exit 0
