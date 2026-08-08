<#
.SYNOPSIS
Runs the Admin API (and optionally the Bridge Agent) against the local SQLite database.

.DESCRIPTION
The connection string is passed as an absolute path so the app writes to <repo>/data/bridge.db
regardless of the working directory dotnet run happens to pick.
#>
[CmdletBinding()]
param(
    [switch]$WithAgent,
    [string]$Environment = 'Development'
)

. (Join-Path $PSScriptRoot '_common.ps1')

Push-Location $RepoRoot
try {
    if (-not (Test-Path $DbPath)) {
        throw "Database not found at $DbPath. Run ./scripts/reset-local.ps1 first."
    }

    $agent = $null
    if ($WithAgent) {
        Set-BridgeEnvironment -Environment $Environment -LogPrefix 'agent'
        Write-Host '==> Starting Bridge.Agent' -ForegroundColor Cyan
        $agent = Start-Process dotnet -PassThru -NoNewWindow `
            -ArgumentList 'run', '--project', 'src/Bridge.Agent', '--no-launch-profile'
    }

    Set-BridgeEnvironment -Environment $Environment -LogPrefix 'adminapi'

    try {
        Write-Host "==> Starting Bridge.AdminApi on $AdminApiUrl (Ctrl+C to stop)" -ForegroundColor Cyan
        dotnet run --project src/Bridge.AdminApi --no-launch-profile
    }
    finally {
        if ($agent -and -not $agent.HasExited) {
            Write-Host '==> Stopping Bridge.Agent' -ForegroundColor Cyan
            Stop-Process -Id $agent.Id -Force -ErrorAction SilentlyContinue
        }
    }
}
finally {
    Pop-Location
}
