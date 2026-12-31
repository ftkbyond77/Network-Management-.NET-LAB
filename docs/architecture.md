# Architecture

```mermaid
flowchart LR
  NIC[Network adapter] -->|Npcap / libpcap| C[Collector]
  C -->|HTTPS + key: totals every 5 s, live sample every second| W[nginx: HTTPS]
  B[Browser: Angular] -->|HTTPS, cookie login| W
  W --> API[ASP.NET Core API]
  API -->|SignalR: live numbers, something changed| B
  API <--> DB[(SQL Server)]
  API -->|OpenTelemetry| P[Prometheus] --> G[Grafana]
```

## Projects

| Project | Job | May use |
|---|---|---|
| `NetworkManagement.Domain` | Entities and enums | nothing |
| `NetworkManagement.Application` | Rules: aggregation, bandwidth, anomaly detectors, contracts, validation | Domain |
| `NetworkManagement.Infrastructure` | EF Core, packet capture, ping, network tests | Application |
| `NetworkManagement.API` | HTTP, login, SignalR, background jobs | all above |
| `NetworkManagement.Worker` | The collector: a separate program | all above except API |
| `NetworkManagement` | Console app from the lessons (`monitor`, `watch`, `demo`) | all above except API |
| `frontend/network-management-ui` | Angular website | the HTTP API |

`NetworkManagement.ArchitectureTests` fails the build when a project breaks these rules.

## How traffic travels

1. The collector copies packet headers (at most 512 bytes) into a bounded queue. If processing is too slow, packets are dropped **and counted**; memory never grows without limit.
2. Every 5 seconds it sends totals per conversation. Packet contents are never sent or stored. DNS names are, and on Windows the name of the program that owns the connection.
3. Every second it also sends a small live sample. The API passes it on to open browsers and keeps the last 5 minutes in memory. It is not stored.
4. Each batch has an ID. If the collector sends a batch again after a network error, the database ignores the copy.
5. The API stores the batch, updates connections, and tells open browsers through SignalR. Browsers then ask the API for new numbers.
6. A background job compares the last minute with the 30 minutes before it and stores anomalies.

## Decisions

**One API process instead of microservices.** Storage, analysis and SignalR share one process. One computer and one team do not gain from splitting it, and SignalR would then need Redis. The collector is separate because it must run where the network adapter is.

**The collector asks; the server never calls it.** A "start capture" click is stored in the database. The collector reads it in the answer to its next heartbeat. This works through firewalls and from Docker.

**Cookie login instead of a token in the browser.** The cookie is `HttpOnly` and `SameSite=Strict`: scripts cannot read it and other websites cannot send it. The website and API share one address, so CORS stays off.

**Bandwidth = bytes ÷ measured time.** The window is measured, not assumed to be exactly 5 seconds. Bandwidths of two adapters are added; their times are not.

**Real data only.** There is no traffic generator. A page without measurements says so instead of showing an example. The simulation page is separate: it calculates everything in the browser and never touches the API.

**Two rhythms.** One second is right for eyes, but would fill the database five times faster. So the database gets 5-second windows, and the live view gets one-second samples that are forgotten.

**Metrics are pushed to Prometheus** with the OpenTelemetry protocol, because the OpenTelemetry endpoint for scraping is still a preview package.

## Security

**Accounts**
- Roles: *Viewer* reads, *Operator* also controls captures, devices and tests, *Admin* also manages users and reads the audit log.
- Passwords are stored with PBKDF2 (SHA-512, 210,000 rounds) and salt. Older hashes become stronger at the next sign-in.
- Two-factor sign-in with an authenticator app (TOTP, RFC 6238), a code works once, 8 recovery codes. Every user turns it on under Settings.
- Five wrong passwords or codes lock an account for 15 minutes. Login, tests and all requests have rate limits.

**Encryption**
- On the way: only HTTPS, TLS 1.2 and 1.3 with forward secrecy. Plain http redirects. Without an own certificate the platform creates one; the collector accepts exactly that one.
- At rest: the keys for sessions and two-factor secrets are encrypted in the database with AES-256-GCM. The secret for that (`DATA_ENCRYPTION_KEY`) is not in the database. Traffic records are not encrypted; protect the disk, for example with BitLocker.
- The cookie has the prefix `__Host-` and is `Secure`, `HttpOnly` and `SameSite=Strict`. The website sends a Content Security Policy and the other usual headers.
- Between nginx, the API and SQL Server, traffic stays inside Docker's network on one computer. Prometheus and the metrics are there too.

**Security tests**
- A test accepts only the **name of a target**, never an address. The address is looked up and checked when the test runs, and the test connects to exactly that address.
- Internet targets: until the owner proves control with a DNS record or a file, only tests that do what every visitor does are possible. A proof is valid for 90 days.
- Local addresses can only be added by an administrator who confirms the permission. The computer itself, link-local addresses (cloud metadata) and the platform's own container network are always refused.
- No shell commands are run. One test at a time, with limits on rate and duration. Everything is in the audit log.

**Containers** run without root and without Linux capabilities. The API has its own database login that reaches only its database.

## Not implemented

NetFlow/IPFIX, SNMP, machine-learning detection, Nmap or OWASP ZAP integration, distributed tracing, sending alerts by e-mail or chat, more than one API instance, program names on Linux.
