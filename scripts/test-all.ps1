<#
.SYNOPSIS
Restore, build and run every automated test in the solution.
#>
[CmdletBinding()]
param([string]$Configuration = 'Debug')

. (Join-Path $PSScriptRoot '_common.ps1')

Push-Location $RepoRoot
try {
    Invoke-Checked 'dotnet restore' { dotnet restore }
    Invoke-Checked 'dotnet build'   { dotnet build --no-restore -c $Configuration --nologo }
    Invoke-Checked 'dotnet test'    { dotnet test --no-build -c $Configuration --nologo }

    Write-Host 'All automated tests passed.' -ForegroundColor Green
}
finally {
    Pop-Location
}
