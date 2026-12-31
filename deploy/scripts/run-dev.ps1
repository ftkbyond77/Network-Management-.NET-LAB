# Runs the API or a collector on this computer with the settings from .env.
param([ValidateSet('api', 'collector')][string]$Program = 'api')
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."
$values = @{}
Get-Content (Join-Path $root '.env') | Where-Object { $_ -match '^\s*([A-Z_]+)=(.*)$' } | ForEach-Object { $values[$Matches[1]] = $Matches[2] }

if ($Program -eq 'api') {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:Authentication__InitialAdminUser = $values.ADMIN_USER
    $env:Authentication__InitialAdminPassword = $values.ADMIN_PASSWORD
    $env:Authentication__CollectorApiKey = $values.COLLECTOR_API_KEY
    $env:Authentication__DataEncryptionKey = $values.DATA_ENCRYPTION_KEY
    dotnet run --project "$root\src\NetworkManagement.API"
}
else {
    $env:Collector__ApiKey = $values.COLLECTOR_API_KEY
    dotnet run --project "$root\src\NetworkManagement.Worker"
}
