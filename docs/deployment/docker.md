# Run with Docker

```powershell
deploy\scripts\new-env.ps1          # once: creates .env with random secrets
docker compose up --build -d
```

Open <https://localhost:8443>. Sign in with `ADMIN_USER` and `ADMIN_PASSWORD` from `.env`.

With metrics and Grafana (<http://localhost:3000>, user `admin`, `GRAFANA_PASSWORD`): set `OTLP_METRICS_ENDPOINT=http://prometheus:9090/api/v1/otlp/v1/metrics` in `.env`, then

```powershell
docker compose --profile monitoring up -d
```

| Container | Job |
|---|---|
| `database` | SQL Server; `docker-compose.override.yml` opens it on `localhost,14333` for development |
| `database-setup` | creates the database and the API's login, then stops |
| `api`, `web` | the platform; only `web` has public ports: 8443, and 8088, which leads to it |
| `collector` | only with the profile `linux-collector` on a Linux host. On Windows see [real traffic](native-collector.md) |
| `lab` | harmless target for security tests, on its own network |
| `prometheus`, `grafana` | only with the `monitoring` profile |

`docker compose down` keeps the data. Adding `--volumes` deletes it.

## Certificate

`web` creates a certificate for `localhost` at its first start and renews it 30 days before it ends. Browsers warn, because nobody they know signed it. Two ways out:

- Only this computer: run `deploy\scripts\trust-certificate.ps1`. Windows asks before it trusts the certificate.
- Own domain: put `tls.crt` (with the chain) and `tls.key` from your authority into the volume, then restart `web`. The platform never overwrites them, and does not renew them either.

After a new certificate, start the collector again with `start.ps1` or `install-collector.ps1`, because it accepts only the one it knows.

## Before real production use

- **SQL Server Developer edition is not licensed for production.** Set `MSSQL_PID` to `Express` (free, up to 10 GB) or a paid edition.
- **Use a certificate of a public authority** when other people open the website.
- Keep a copy of `DATA_ENCRYPTION_KEY` outside this computer.
- Changing `SQL_PASSWORD` in `.env` later does not change it in an existing database.
- Back up the database and practise restoring it.
