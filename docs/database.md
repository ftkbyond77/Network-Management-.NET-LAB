# Database

SQL Server with EF Core migrations in `src/NetworkManagement.Infrastructure/Persistence/Migrations`. All times are UTC.

| Table | One row is | Kept |
|---|---|---|
| `TrafficSnapshots` | Totals of one adapter for about 5 seconds | 90 days |
| `Flows` | One direction of a conversation in one snapshot | 7 days |
| `Connections` | A conversation from first to last packet | 7 days |
| `DnsQueries` | How often a name was asked for in one snapshot | 7 days |
| `Devices`, `DeviceChecks` | A pinged device, and each check | checks 30 days |
| `Anomalies` | A finding | 30 days |
| `SecurityTests`, `SecurityTestResult` | A test and its steps | not deleted |
| `SecurityTargets` | A target that a user added, with its proof of ownership | not deleted |
| `Users`, `AuditLogs` | | audit 365 days |
| `Collectors`, `CollectorInterface` | | |
| `DataProtectionKeys` | Keys that protect login cookies and two-factor secrets, encrypted | |

`Flows` grows fastest. `DataRetention` in the settings changes the times; a job deletes old rows every hour in steps of 5,000.

Charts read `TrafficSnapshots`, which is small. Filters on an address or port need `Flows`, so those cannot look further back than 7 days.

```powershell
dotnet tool restore
dotnet ef migrations add NameOfChange -p src/NetworkManagement.Infrastructure -o Persistence/Migrations
```

The API applies migrations when it starts. With several API instances, set `Database:MigrateOnStartup` to `false` and run `dotnet ef database update` once from the pipeline.

Live samples are not in the database.

**Backup:** back up the database `NetworkManagement`, and keep `DATA_ENCRYPTION_KEY` from `.env` in another safe place. Without it everybody signs in again and sets up two-factor sign-in again; the traffic data stays readable. In Docker the files are in the volume `network-management_database`; `docker compose down --volumes` deletes them.
