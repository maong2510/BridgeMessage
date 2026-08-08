<#
.SYNOPSIS
Runs the Phase 1 acceptance scenario end to end on the fake connectors.

.DESCRIPTION
Starts the real Bridge Agent host with Demo:Enabled=true. The host seeds one tenant with a two-way
Zalo <-> Viber mapping, injects messages into the fake connectors and prints what the bridge actually
delivered. Everything except the connectors is production code, so a green run means the wiring works,
not just the classes.

Exits non-zero if any check fails, so it can gate a build.

.PARAMETER Fresh
Reset the local database first. Off by default because the demo seed is idempotent.
#>
[CmdletBinding()]
param([switch]$Fresh)

. (Join-Path $PSScriptRoot '_common.ps1')

Push-Location $RepoRoot
try {
    if ($Fresh) {
        & (Join-Path $PSScriptRoot 'reset-local.ps1')
    }

    New-Item -ItemType Directory -Force -Path $DataDir, $LogDir | Out-Null
    Set-BridgeEnvironment -LogPrefix 'demo'
    $env:Demo__Enabled = 'true'

    try {
        Invoke-Checked 'dotnet run --project src/Bridge.Agent' {
            dotnet run --project src/Bridge.Agent --no-launch-profile
        }
        Write-Host 'DEMO SCRIPT PASSED' -ForegroundColor Green
    }
    finally {
        Remove-Item Env:\Demo__Enabled -ErrorAction SilentlyContinue
    }
}
finally {
    Pop-Location
}
