# API

Base path `/api/v1`. During development, Swagger is at <http://localhost:5080/swagger>.

Sign in with `POST /auth/login` `{ "userName", "password", "code" }`. `code` is only for users with two-factor sign-in; without it the answer is 401 with `"needsCode": true`. The answer sets a cookie. Errors use `application/problem+json`.

| Path | Role | What |
|---|---|---|
| `POST /auth/login`, `POST /auth/logout`, `GET /auth/me`, `POST /auth/password` | | Session |
| `GET /auth/two-factor`, `POST /auth/two-factor/setup`, `enable`, `disable` | | Second factor of the own account |
| `GET/POST /users`, `PUT /users/{id}`, `POST /users/{id}/reset-two-factor` | Admin | Users |
| `GET /dashboard/summary` | Viewer | Numbers of the overview page |
| `GET /network/interfaces`, `GET /network/collectors` | Viewer | Adapters and collectors |
| `POST /network/collectors/{id}/start`, `/stop` | Operator | Control a capture |
| `GET /traffic/overview`, `protocols`, `top-talkers`, `top-destinations`, `top-ports`, `top-programs`, `dns`, `packet-sizes`, `history`, `flows` | Viewer | Traffic |
| `GET /bandwidth/current`, `history`, `live` (last 5 minutes, every second); `GET /statistics/interfaces` | Viewer | Bandwidth |
| `GET /connections/active`, `history`, `frequency`, `sockets` | Viewer | Connections |
| `GET /devices`, `GET /devices/{id}/history` | Viewer | Pinged devices |
| `POST /devices`, `DELETE /devices/{id}` | Operator | |
| `GET /anomalies`, `GET /anomalies/{id}` | Viewer | Findings |
| `POST /anomalies/{id}/acknowledge` | Operator | |
| `GET /security/targets`, `GET /security/scans`, `/scans/{id}`, `/scans/{id}/report` | Viewer | Tests, CSV report |
| `POST /security/scans`, `POST /security/scans/{id}/cancel` | Operator | |
| `POST /security/targets`, `POST /security/targets/{id}/verify`, `DELETE /security/targets/{id}` | Operator | Own targets; local addresses need Admin |
| `GET /system/health`, `/system/metrics` | Viewer | The platform itself |
| `GET /system/audit` | Admin | Who did what |
| `POST /ingest/heartbeat`, `/ingest/traffic`, `/ingest/live` | Collector key | Only for collectors |

Outside `/api/v1`: `/health/live`, `/health/ready` (no login, one word) and the SignalR hub `/hubs/dashboard`.

**Filters** for traffic, bandwidth and connections: `minutes` (default 60) or `from` and `to` in UTC, up to 31 days; `collectorId`, `interfaceName`, `protocol`, `ip`, `port`. Lists take `page`, `pageSize` (up to 200), `sort`, `descending`.

History answers have about 120 points. Traffic and connection history leave out the newest, still incomplete interval.
