<#
.SYNOPSIS
Asserts that GET /health returns Healthy.

.DESCRIPTION
If the Admin API is not already listening, this starts one, checks it, and stops it again,
so the script is runnable on its own without run-local.ps1 in another window.
#>
[CmdletBinding()]
param([int]$TimeoutSeconds = 60)

. (Join-Path $PSScriptRoot '_common.ps1')

function Get-Health {
    param([int]$TimeoutSec = 3)
    try {
        Invoke-WebRequest -Uri "$AdminApiUrl/health" -TimeoutSec $TimeoutSec -UseBasicParsing
    }
    catch { $null }
}

Push-Location $RepoRoot
try {
    $started = $null

    if (-not (Get-Health)) {
        if (-not (Test-Path $DbPath)) {
            throw "Database not found at $DbPath. Run ./scripts/reset-local.ps1 first."
        }

        Set-BridgeEnvironment -LogPrefix 'adminapi'

        Write-Host '==> Starting Bridge.AdminApi for the smoke test' -ForegroundColor Cyan
        $started = Start-Process dotnet -PassThru -NoNewWindow `
            -ArgumentList 'run', '--project', 'src/Bridge.AdminApi', '--no-launch-profile'
    }

    try {
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        $response = $null
        while (-not $response -and (Get-Date) -lt $deadline) {
            $response = Get-Health
            if (-not $response) { Start-Sleep -Seconds 2 }
        }

        if (-not $response) {
            throw "SMOKE TEST FAILED: $AdminApiUrl/health did not respond within $TimeoutSeconds seconds."
        }

        $body = $response.Content.Trim()
        Write-Host "GET $AdminApiUrl/health -> $($response.StatusCode) $body"

        if ($body -ne 'Healthy') {
            throw "SMOKE TEST FAILED: expected 'Healthy', got '$body'."
        }

        Write-Host 'SMOKE TEST PASSED' -ForegroundColor Green
    }
    finally {
        if ($started -and -not $started.HasExited) {
            Write-Host '==> Stopping Bridge.AdminApi' -ForegroundColor Cyan
            Stop-Process -Id $started.Id -Force -ErrorAction SilentlyContinue
        }
    }
}
finally {
    Pop-Location
}
