<#
.SYNOPSIS
Deletes the local SQLite database and logs, then recreates the schema from migrations.
#>
[CmdletBinding()]
param([switch]$KeepLogs)

. (Join-Path $PSScriptRoot '_common.ps1')

Push-Location $RepoRoot
try {
    if (Test-Path $DbPath) {
        Write-Host "==> Removing $DbPath" -ForegroundColor Cyan
        Remove-Item $DbPath -Force
    }
    Get-ChildItem -Path $DataDir -Filter 'bridge.db-*' -ErrorAction SilentlyContinue |
        Remove-Item -Force

    if (-not $KeepLogs -and (Test-Path $LogDir)) {
        Write-Host "==> Clearing $LogDir" -ForegroundColor Cyan
        Remove-Item (Join-Path $LogDir '*') -Force -Recurse -ErrorAction SilentlyContinue
    }

    New-Item -ItemType Directory -Force -Path $DataDir, $LogDir | Out-Null

    Invoke-Checked 'dotnet tool restore' { dotnet tool restore }
    Invoke-Checked 'dotnet ef database update' {
        dotnet ef database update `
            --project src/Bridge.Infrastructure `
            --connection (Get-BridgeConnectionString)
    }

    Write-Host "Local environment reset. Database: $DbPath" -ForegroundColor Green
}
finally {
    Pop-Location
}
