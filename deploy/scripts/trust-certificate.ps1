# Lets browsers of this Windows user trust the platform's own certificate, so the
# warning goes away. Windows asks for confirmation. Undo: certmgr.msc, Trusted Root
# Certification Authorities, "Network Management Platform".
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\collector-settings.ps1"
$settings = Get-CollectorSettings (Resolve-Path "$PSScriptRoot\..\..")
Import-Certificate -FilePath $settings.TrustedCertificate -CertStoreLocation Cert:\CurrentUser\Root
