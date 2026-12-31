# Starts the whole platform with real traffic of this computer:
# the containers first, then the collector in this window. Ctrl+C stops the collector.
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."
Set-Location $root

& "$PSScriptRoot\new-env.ps1"
if ($NoBuild) { docker compose up -d --wait } else { docker compose up -d --build --wait }
if ($LASTEXITCODE -ne 0) { throw 'The containers did not start. See: docker compose logs' }

if (-not (Test-Path "$env:WINDIR\System32\Npcap")) {
    Write-Warning 'Npcap is not installed, so packets cannot be read. Get it from https://npcap.com/#download'
}

. "$PSScriptRoot\collector-settings.ps1"
$settings = Get-CollectorSettings $root
$env:Collector__ApiBaseUrl = $settings.ApiBaseUrl
$env:Collector__ApiKey = $settings.ApiKey
$env:Collector__TrustedCertificate = $settings.TrustedCertificate

Write-Host "Open $($settings.ApiBaseUrl), then Network interfaces, to choose the adapter."
dotnet run -c Release --project "$root\src\NetworkManagement.Worker"
exit $LASTEXITCODE
