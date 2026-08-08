Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Every script resolves paths from the repo root so nobody has to edit an absolute path.
$script:RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$script:DataDir  = Join-Path $script:RepoRoot 'data'
$script:LogDir   = Join-Path $script:RepoRoot 'logs'
$script:DbPath   = Join-Path $script:DataDir 'bridge.db'
$script:AdminApiUrl = 'http://localhost:5080'

function Get-BridgeConnectionString {
    "Data Source=$script:DbPath"
}

# `dotnet run` starts the app with its project folder as the working directory, so relative paths in
# appsettings would scatter data and logs across src/. The scripts pin both to the repo root instead.
function Set-BridgeEnvironment {
    param([string]$Environment = 'Development', [Parameter(Mandatory)][string]$LogPrefix)

    $env:ConnectionStrings__Bridge = Get-BridgeConnectionString
    $env:Serilog__WriteTo__file__Args__path = Join-Path $script:LogDir "$LogPrefix-.log"
    $env:ASPNETCORE_ENVIRONMENT = $Environment
    $env:DOTNET_ENVIRONMENT = $Environment
}

function Invoke-Checked {
    param(
        [Parameter(Mandatory)][string]$Description,
        [Parameter(Mandatory)][scriptblock]$Command
    )
    Write-Host "==> $Description" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$Description failed with exit code $LASTEXITCODE"
    }
}
