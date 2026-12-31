# Configuration

Settings are in `appsettings.json`. Environment variables replace them: `AnomalyDetection:PortScanPorts` is `AnomalyDetection__PortScanPorts`. Wrong values stop the program at start with a message. Secrets belong in `.env` (Docker, scripts) or environment variables, never in Git.

## API

| Setting | Default | |
|---|---|---|
| `ConnectionStrings:Platform` | | required |
| `Database:MigrateOnStartup` | `true` | |
| `Authentication:InitialAdminUser`, `InitialAdminPassword` | `admin`, none | used once, when there are no users; 12+ characters |
| `Authentication:CollectorApiKey` | | required, 32+ characters |
| `Authentication:DataEncryptionKey` | | required, 32+ characters; encrypts keys in the database |
| `Authentication:SessionHours` | 8 | |
| `Cors:AllowedOrigins` | none | only when the website has another address |
| `ReverseProxy:Trusted` | `false` | `true` only behind your own proxy |
| `NetworkMonitoring:IntervalSeconds`, `TimeoutSeconds`, `MaxConcurrentDevices` | 10, 3, 10 | device ping |
| `DataRetention:FlowDays`, `SnapshotDays`, `HistoryDays`, `AuditDays` | 7, 90, 30, 365 | |
| `DataRetention:IdleConnectionSeconds` | 120 | silence after which a connection counts as ended |
| `Monitoring:OtlpMetricsEndpoint` | none | empty turns metrics off |

### AnomalyDetection

| Setting | Default | Allowed |
|---|---|---|
| `Enabled`, `IntervalSeconds` | `true`, 10 | 5 to 3600 |
| `CooldownMinutes` | 10 | 1+; the same finding stays quiet this long |
| `BaselineMinutes`, `MinimumBaselineSamples` | 30, 24 | 5 to 1440, 5+ |
| `SpikeDeviations`, `SpikeMinimumMbps` | 4, 5 | 1+, 0+ |
| `BandwidthLimitMbps` | 200 | above 0 |
| `PortScanPorts` | 20 per minute | 5+ |
| `ConnectionsPerMinute` | 400 per source | 10+ |
| `UnansweredPerMinute` | 15 | 5+ |
| `ProtocolShareChange` | 45 percentage points | 5 to 100 |

### SecurityTesting

Users add targets on the page **Security testing**. Targets here are for the server's own network and need no proof. Add only what you own or may test.

```json
"SecurityTesting": {
  "MaxSeconds": 60,
  "MaxRequestsPerSecond": 10,
  "AllowedNetworks": [ "192.168.1.0/24" ],
  "Targets": [
    { "Name": "Web server", "Description": "In the office", "Host": "192.168.1.20",
      "Ports": [ 80, 443 ], "HttpUrl": "http://192.168.1.20/" }
  ]
}
```

## Collector

| Setting | Default | |
|---|---|---|
| `Collector:ApiBaseUrl` | `http://localhost:5080` | HTTPS is required for another computer |
| `Collector:ApiKey` | | the same as in the API |
| `Collector:Name` | computer name | must be different for each collector |
| `Collector:TrustedCertificate` | | certificate file of the platform, when no public authority signed it |
| `Collector:Promiscuous` | `false` | `true` also reads traffic of other computers on a mirror port |
| `Collector:WindowSeconds`, `HeartbeatSeconds` | 5, 2 | |
| `Collector:ChannelCapacity`, `MaxFlowsPerWindow`, `MaxPendingBatches` | 50000, 2000, 240 | memory limits |

## .env

`deploy/scripts/new-env.ps1` creates it, and later adds only what is missing.

| Name | Default | |
|---|---|---|
| `HTTPS_PORT`, `WEB_PORT` | 8443, 8088 | the website, and http that leads to it |
| `WEB_BIND`, `WEB_HOSTNAME` | `127.0.0.1`, `localhost` | set both to let other computers in; delete the volume `certificates` afterwards, so the certificate gets the new name |
| `SQL_PASSWORD`, `API_DB_PASSWORD`, `ADMIN_USER`, `ADMIN_PASSWORD`, `COLLECTOR_API_KEY`, `DATA_ENCRYPTION_KEY` | random | |
| `GRAFANA_PORT`, `GRAFANA_PASSWORD`, `OTLP_METRICS_ENDPOINT` | 3000, random, none | profile `monitoring` |
| `IMAGE_PREFIX`, `IMAGE_TAG` | `network-management`, `local` | |
| `JENKINS_ADMIN_PASSWORD`, `GIT_BRANCH_TO_BUILD` | random, `main` | Jenkins |
