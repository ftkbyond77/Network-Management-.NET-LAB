# Used by start.ps1 and install-collector.ps1: how a collector on this computer reaches the containers.
function Get-CollectorSettings($root) {
    $values = @{}
    Get-Content (Join-Path $root '.env') | Where-Object { $_ -match '^\s*([A-Z_]+)=(.*)$' } | ForEach-Object { $values[$Matches[1]] = $Matches[2] }

    # The certificate is public. The collector accepts exactly this one.
    $folder = Join-Path $root '.certs'
    New-Item -ItemType Directory -Force $folder | Out-Null
    $file = Join-Path $folder 'platform.crt'
    docker compose --project-directory $root cp web:/certs/tls.crt $file | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the certificate. Is the platform running?' }

    @{ ApiBaseUrl = "https://localhost:$($values.HTTPS_PORT)"; ApiKey = $values.COLLECTOR_API_KEY; TrustedCertificate = $file }
}
