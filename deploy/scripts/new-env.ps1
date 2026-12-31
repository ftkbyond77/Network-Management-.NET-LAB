# Creates .env with random secrets for this computer, or adds settings that are
# missing. Existing values never change, because the database keeps the old
# passwords. Git ignores the file.
$ErrorActionPreference = 'Stop'
$target = Join-Path (Resolve-Path "$PSScriptRoot\..\..") '.env'

function New-Secret([int]$length) {
    $letters = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789'
    $bytes = New-Object byte[] $length
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    $random.GetBytes($bytes)
    $random.Dispose()
    -join ($bytes | ForEach-Object { $letters[$_ % $letters.Length] })
}

# Name, value, explanation
$settings = @(
    @('HTTPS_PORT', '8443', 'Address of the website: https://localhost:HTTPS_PORT'),
    @('WEB_PORT', '8088', 'Plain http, which only leads to https'),
    # SQL Server asks for several kinds of characters; the suffix guarantees them.
    @('SQL_PASSWORD', ((New-Secret 24) + '_a1B'), 'SQL Server administrator in the container'),
    @('API_DB_PASSWORD', ((New-Secret 24) + '_a1B'), 'Database login of the API'),
    @('ADMIN_USER', 'admin', 'First sign-in to the website'),
    @('ADMIN_PASSWORD', (New-Secret 20), 'Only used once, when the database is new'),
    @('COLLECTOR_API_KEY', (New-Secret 48), 'Shared by the API and the collectors'),
    @('DATA_ENCRYPTION_KEY', (New-Secret 48), 'Encrypts the keys in the database. Keep a copy: without it two-factor apps must be set up again'),
    @('GRAFANA_PORT', '3000', 'Only for the profile "monitoring"'),
    @('GRAFANA_PASSWORD', (New-Secret 20), 'Sign in to Grafana as admin'),
    @('OTLP_METRICS_ENDPOINT', '', 'Set to http://prometheus:9090/api/v1/otlp/v1/metrics to send metrics'),
    @('IMAGE_PREFIX', 'network-management', 'Name of the images'),
    @('IMAGE_TAG', 'local', 'Tag of the images'),
    @('JENKINS_ADMIN_PASSWORD', (New-Secret 20), 'Sign in to Jenkins as admin'),
    @('GIT_BRANCH_TO_BUILD', 'main', 'The branch that Jenkins builds')
)

$old = if (Test-Path $target) { [IO.File]::ReadAllText($target) } else { "# Settings and secrets of this computer. Never commit this file.`n" }
$missing = @($settings | Where-Object { $old -notmatch "(?m)^$($_[0])=" })

if ($missing.Count -eq 0) {
    Write-Host "$target is complete. Nothing was changed."
    exit 0
}

$added = $missing | ForEach-Object { "`n# $($_[2])`n$($_[0])=$($_[1])`n" }
[IO.File]::WriteAllText($target, $old.TrimEnd() + "`n" + (-join $added))

Write-Host "Added to ${target}: $(($missing | ForEach-Object { $_[0] }) -join ', ')"
Write-Host "ADMIN_USER and ADMIN_PASSWORD in this file are for the first sign-in."
