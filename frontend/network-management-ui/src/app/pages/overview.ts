import { Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { Live } from '../core/live';
import { Filters } from '../core/filters';
import { liveQuery } from '../core/live-query';
import {
  AddressUsage, Anomaly, BandwidthHistory, Collector, ConnectionPoint, DashboardSummary, Paged, ProtocolUsage,
} from '../core/models';
import { Realtime } from '../core/realtime';
import { BarItem, BarList, TimeChart, colors, protocolColors, toTimeData } from '../shared/charts';
import { FormatPipe, formatEnd, formatBits, formatBytes, formatCount, words } from '../shared/format';
import { Kpi, NoTraffic, PageHeader, QueryState, Status } from '../shared/ui';

@Component({
  imports: [PageHeader, NoTraffic, Kpi, QueryState, Status, TimeChart, BarList, FormatPipe, RouterLink, MatButtonModule],
  template: `
    <app-page-header title="Overview" text="What is happening on the network" [range]="true" />
    <app-query-state [query]="summary" />
    @if (nothingRuns()) { <app-no-traffic /> }

    @if (summary.data(); as s) {
      <div class="grid">
        <app-kpi class="w3" label="Total traffic" [value]="s.traffic.bytes | as: 'bytes'"
                 [note]="(s.traffic.packets | as: 'count') + ' packets'" />
        <app-kpi class="w3" label="Bandwidth now" [value]="live.isLive() ? (live.bitsIn() + live.bitsOut() | as: 'bits') : 'Not measured'" [note]="nowNote()" [spark]="spark()" />
        <app-kpi class="w3" label="Open connections" [value]="s.openConnections | as: 'count'" note="seen in captured packets" />
        <app-kpi class="w3" label="Unique IP addresses" [value]="s.traffic.uniqueAddresses | as: 'count'"
                 [note]="(s.traffic.uniqueSources | as: 'count') + ' sent traffic'" />
      </div>
    }

    <div class="grid">
      <section class="card w8">
        <header><h2>Bandwidth</h2></header>
        <app-query-state [query]="bandwidth" />
        <app-time-chart label="Incoming and outgoing bandwidth over time" [data]="bandwidthData()" [format]="formatBits" />
      </section>

      <section class="card w4">
        <header><h2 class="grow">Status</h2><a mat-button routerLink="/interfaces">Manage collectors</a></header>
        <div class="stack">
          @for (c of collectors.data(); track c.id) {
            <div class="row">
              <div class="grow"><strong>{{ c.name }}</strong><p class="muted">{{ c.machineName }}</p></div>
              <app-status [value]="c.isRunning ? 'Capturing' : c.isOnline ? 'Stopped' : 'Offline'" />
            </div>
          } @empty { <p class="empty">No collector has connected yet.</p> }
          @if (summary.data(); as s) {
            <div class="row"><a class="grow" routerLink="/devices">Devices online</a><strong>{{ s.devicesOnline }} of {{ s.devicesTotal }}</strong></div>
            <div class="row"><a class="grow" routerLink="/anomalies">Open anomalies</a><strong>{{ s.openAnomalies }}</strong></div>
            <div class="row"><span class="grow">Packets the collector missed</span><strong>{{ s.traffic.packetsDropped | as: 'count' }}</strong></div>
          }
        </div>
      </section>

      <section class="card">
        <header><h2 class="grow">Busiest right now</h2><a mat-button routerLink="/live">Open live view</a></header>
        <div class="table-wrap"><table class="data">
          <thead><tr><th>Program</th><th>From</th><th>To</th><th>Name</th><th>Protocol</th><th class="num">Speed</th></tr></thead>
          <tbody>@for (f of live.flows().slice(0, 5); track $index) {
            <tr><td>{{ f.process ?? 'Unknown' }}</td><td class="mono">{{ formatEnd(f.sourceIp, f.sourcePort) }}</td><td class="mono">{{ formatEnd(f.destinationIp, f.destinationPort) }}</td>
              <td>{{ f.remoteName }}</td><td>{{ f.protocol | as: 'words' }}</td><td class="num">{{ f.bytes * 8 | as: 'bits' }}</td></tr>
          } @empty { <tr><td colspan="6" class="empty">{{ live.isLive() ? 'Quiet at the moment.' : 'Nothing is being captured.' }}</td></tr> }</tbody>
        </table></div>
      </section>

      <section class="card w4">
        <header><h2>Protocols</h2></header>
        <app-query-state [query]="protocols" /><app-bar-list [items]="protocolItems()" />
      </section>
      <section class="card w4">
        <header><h2 class="grow">Top talkers</h2><a mat-button routerLink="/analytics">See analytics</a></header>
        <app-query-state [query]="talkers" /><app-bar-list [items]="talkerItems()" [mono]="true" />
      </section>
      <section class="card w4">
        <header><h2 class="grow">Latest anomalies</h2><a mat-button routerLink="/anomalies">See all</a></header>
        <app-query-state [query]="anomalies" />
        <div class="stack">
          @for (a of anomalies.data()?.items; track a.id) {
            <div><div class="row"><app-status [value]="a.severity" /><strong>{{ a.type | as: 'words' }}</strong>
              <span class="muted">{{ a.timeUtc | as: 'time' }}</span></div><p class="muted">{{ a.explanation }}</p></div>
          } @empty { <p class="empty">No open anomalies.</p> }
        </div>
      </section>

      <section class="card">
        <header><h2>New connections</h2></header>
        <app-query-state [query]="activity" />
        <app-time-chart label="New connections over time" kind="bar" [data]="activityData()" [format]="formatCount" />
      </section>
    </div>`,
})
export class OverviewPage {
  private readonly filters = inject(Filters);
  private readonly realtime = inject(Realtime);
  private readonly traffic = this.realtime.on('traffic');
  protected readonly live = inject(Live);
  protected readonly formatEnd = formatEnd;
  protected readonly formatBits = formatBits;
  protected readonly formatCount = formatCount;

  private readonly from = (url: string) => () => ({ url: `/api/v1/${url}`, params: this.filters.params() });
  protected readonly summary = liveQuery<DashboardSummary>(this.from('dashboard/summary'), { on: this.traffic });
  protected readonly bandwidth = liveQuery<BandwidthHistory>(this.from('bandwidth/history'), { on: this.traffic });
  protected readonly protocols = liveQuery<ProtocolUsage[]>(this.from('traffic/protocols'));
  protected readonly talkers = liveQuery<AddressUsage[]>(
    () => ({ url: '/api/v1/traffic/top-talkers', params: { ...this.filters.params(), count: 5 } }));
  protected readonly activity = liveQuery<ConnectionPoint[]>(this.from('connections/frequency'));
  protected readonly collectors = liveQuery<Collector[]>(
    () => ({ url: '/api/v1/network/collectors' }), { on: this.realtime.on('collector') });
  protected readonly anomalies = liveQuery<Paged<Anomaly>>(
    () => ({ url: '/api/v1/anomalies', params: { onlyOpen: true, pageSize: 3 } }), { on: this.realtime.on('anomaly') });

  protected readonly nothingRuns = computed(() => this.collectors.data()?.every((c) => !c.isRunning) ?? false);
  protected readonly spark = computed(() => this.live.points().slice(-60).map((p) => p.bitsInPerSecond + p.bitsOutPerSecond));
  protected readonly nowNote = computed(() => this.live.isLive()
    ? `${formatBits(this.live.bitsIn())} in, ${formatBits(this.live.bitsOut())} out` : 'No collector is capturing');

  protected readonly bandwidthData = computed(() => toTimeData(this.bandwidth.data()?.points ?? [], [
    { name: 'Incoming', color: colors.first, value: (p) => p.bitsInPerSecond },
    { name: 'Outgoing', color: colors.second, value: (p) => p.bitsOutPerSecond },
  ]));
  protected readonly activityData = computed(() => toTimeData(this.activity.data() ?? [], [
    { name: 'New connections', color: colors.first, value: (p) => p.newConnections },
  ]));
  protected readonly protocolItems = computed(() => protocolBars(this.protocols.data() ?? []));
  protected readonly talkerItems = computed(() => (this.talkers.data() ?? []).map((t): BarItem =>
    ({ label: t.ipAddress, note: t.deviceName ?? undefined, value: t.bytes, text: formatBytes(t.bytes) })));
}

export function protocolBars(rows: ProtocolUsage[]): BarItem[] {
  const total = rows.reduce((sum, row) => sum + row.bytes, 0) || 1;
  return rows.map((row) => ({
    label: words(row.protocol), note: formatBytes(row.bytes), value: row.bytes,
    text: `${(100 * row.bytes / total).toFixed(1)}%`, color: protocolColors[row.protocol],
  }));
}
