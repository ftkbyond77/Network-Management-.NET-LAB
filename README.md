# Network-Management-.NET-LAB
Network Management and Traffic Analytics Platform by .NET


Cover


- Network Collector
- Traffic Analyzer
- Bandwidth Monitor
- Connection Monitor
- Traffic Statistics
- Anomaly Detection
- REST API
- Dashboard Backend


## Quick start

Needs Docker Desktop. For real traffic on Windows also the .NET 10 SDK and [Npcap](https://npcap.com/#download).

```powershell
deploy\scripts\start.ps1
```

This creates `.env` with random secrets, starts the containers, and runs the collector in the window. Then:

1. Open <https://localhost:8443>. The platform made its own certificate, so the browser shows a warning once. `deploy\scripts\trust-certificate.ps1` removes it.
2. Sign in with `ADMIN_USER` and `ADMIN_PASSWORD` from `.env`.
3. On **Network interfaces**, choose the adapter with your IP address and select **Start capture**.

Every number on the monitoring pages is measured. Without a collector they stay empty. Only the page **Security simulation** shows invented examples, and it says so.

## Develop

Needs the .NET 10 SDK, Node 24 or newer, and SQL Server (see `ConnectionStrings` in `src/NetworkManagement.API/appsettings.Development.json`). Run each in its own terminal:

```powershell
deploy\scripts\run-dev.ps1 api          # http://localhost:5080/swagger
deploy\scripts\run-dev.ps1 collector
cd frontend\network-management-ui; npm install; npm start    # http://localhost:4200
```

The console app from the first lessons still works:

```powershell
dotnet run --project NetworkManagement              # check every device once
dotnet run --project NetworkManagement -- watch     # repeat until Ctrl+C
dotnet run --project NetworkManagement -- demo      # v3 lesson, sample data
```

## Test

```powershell
dotnet build NetworkManagement.sln
dotnet test NetworkManagement.sln --no-build        # integration tests need SQL Server
cd frontend\network-management-ui
npx ng test --watch=false
$env:BASE_URL = 'https://localhost:8443'
npx playwright test                                 # needs the running platform
```

Build first: `dotnet test` alone does not rebuild the console app. Two groups of tests can be skipped with `--filter`: `Category!=Network` (real pings) and `Category!=Npcap` (needs Npcap).

## Documents

- [Architecture and decisions](docs/architecture.md)
- [API](docs/api.md), [database](docs/database.md), [configuration](docs/configuration.md)
- [Docker](docs/deployment/docker.md), [real traffic](docs/deployment/native-collector.md), [Jenkins and GitHub](docs/deployment/ci-cd.md)
- [Final report](docs/final-report.md)
