# Capture real traffic

A container on Windows or macOS sees only Docker's own network. To watch your real network, run the collector directly on the computer. It can send to the API in Docker.

Capture only networks that you own or may monitor. The collector sees the traffic of its own computer, plus broadcasts. To see a whole network, connect it to a mirror (SPAN) port and set `Collector:Promiscuous` to `true`.

## Try it on Windows

1. Install [Npcap](https://npcap.com/#download).
2. Run `deploy\scripts\start.ps1`. It starts the platform and then the collector in the same window. With `-NoBuild` it uses the images that are already there.
3. Open **Network interfaces** on the website, choose the adapter and select **Start capture**. An optional filter uses the same syntax as Wireshark's *capture* filter, for example `tcp port 443`.

The platform remembers the choice: next time the capture starts by itself.

## Start and stop on the website

- **Button** at the top of every page: starts with the adapter and filter of last time, or stops.
- **Console** (the button beside it): type `start 3 tcp port 443`, `filter udp port 53`, `filter off`, `stop`, `adapters`, `status`, `packets 20`. `help` lists everything.

Both send the same order: website, API, collector (at its next heartbeat), Npcap in the kernel. The answer comes from the collector itself, so an invalid filter shows Npcap's own message. The console knows only its own commands; it never runs programs or a shell. Both need the role Operator, and every order is in the audit log.

The collector must already run, because a website cannot start programs on a computer. Install it as a service, see below, and the button always works.

## Install as a Windows service

In PowerShell as administrator, while the platform runs:

```powershell
deploy\scripts\install-collector.ps1
```

The service starts with Windows. The key is in a file that only administrators can read. `install-collector.ps1 -Remove` removes everything.

## Linux host

```bash
docker compose --profile linux-collector up -d
```

## Program and server names

On Windows the collector asks the system which program owns a connection. A connection that lasts less than a second can end before that. Server names come from DNS answers that the collector saw; browsers with encrypted DNS leave them empty.

## Problems

| Message or symptom | Cause |
|---|---|
| Collector stays "Offline" | Wrong address, key or certificate. Look at the collector's console. After a new certificate, run the script again. |
| No adapters | Npcap is missing, or it was installed for administrators only |
| Capturing, but no traffic | Wrong adapter. With Wi-Fi, choose the one that has your IP address. |
| "Packets the collector missed" grows | Too much traffic. Use a capture filter. |
