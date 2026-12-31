#Requires -RunAsAdministrator
# Installs the collector as a Windows service, so real traffic arrives without an open window.
# Run it again after an update. Remove: install-collector.ps1 -Remove
param([switch]$Remove)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."
$name = 'NetworkManagementCollector'
$folder = Join-Path $env:ProgramFiles $name

if (Get-Service $name -ErrorAction SilentlyContinue) {
    Stop-Service $name
    sc.exe delete $name | Out-Null
}
if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
if ($Remove) { Write-Host 'Removed.'; exit 0 }

. "$PSScriptRoot\collector-settings.ps1"
$settings = Get-CollectorSettings $root

dotnet publish "$root\src\NetworkManagement.Worker" -c Release -o $folder
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
Copy-Item $settings.TrustedCertificate (Join-Path $folder 'platform.crt')

# Other users of this computer must not read the key: only administrators and the service.
$file = Join-Path $folder 'appsettings.Production.json'
New-Item -ItemType File $file | Out-Null
icacls $file /inheritance:r /grant '*S-1-5-32-544:F' '*S-1-5-18:F' | Out-Null
@{ Collector = @{
        ApiBaseUrl = $settings.ApiBaseUrl
        ApiKey = $settings.ApiKey
        TrustedCertificate = Join-Path $folder 'platform.crt'
    } } | ConvertTo-Json | Set-Content $file -Encoding UTF8

New-Service $name -BinaryPathName "`"$folder\NetworkManagement.Worker.exe`"" -DisplayName 'Network Management Collector' -StartupType Automatic | Out-Null
Start-Service $name
Write-Host 'The collector runs. Choose the adapter on the page "Network interfaces".'
