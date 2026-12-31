import { Component, computed, inject } from '@angular/core';
import { Live } from '../core/live';
import { Filters } from '../core/filters';
import { liveQuery } from '../core/live-query';
import { BandwidthHistory, BandwidthNow, InterfaceUsage } from '../core/models';
import { Realtime } from '../core/realtime';
import { TimeChart, colors, toTimeData } from '../shared/charts';
import { FormatPipe, formatBits } from '../shared/format';
import { Kpi, PageHeader, QueryState } from '../shared/ui';

@Component({
  imports: [PageHeader, QueryState, TimeChart, Kpi, FormatPipe],
  template: `
    <app-page-header title="Bandwidth" text="How fast data moves through each adapter" [range]="true" />

    <div class="grid">
      <app-kpi class="w3" label="Incoming now" [value]="live.bitsIn() | as: 'bits'" [note]="nowNote()" [spark]="sparkIn()" />
      <app-kpi class="w3" label="Outgoing now" [value]="live.bitsOut() | as: 'bits'" [note]="nowNote()" [spark]="sparkOut()" />
      <app-kpi class="w3" label="Average in this period" [value]="history.data()?.averageBitsPerSecond ?? 0 | as: 'bits'" />
      <app-kpi class="w3" label="Peak in this period" [value]="history.data()?.peakBitsPerSecond ?? 0 | as: 'bits'" />
    </div>

    <section class="card">
      <header><h2>Bandwidth over time</h2>
        @if (history.data(); as h) { <span class="muted">One point is {{ h.bucketSeconds | as: 'duration' }}</span> }</header>
      <app-query-state [query]="history" />
      <app-time-chart label="Incoming and outgoing bandwidth over time" [data]="chart()" [format]="formatBits" />
    </section>

    <section class="card">
      <header><h2>By adapter</h2></header>
      <app-query-state [query]="interfaces" />
      <div class="table-wrap"><table class="data">
        <thead><tr><th>Collector</th><th>Adapter</th><th class="num">Incoming now</th><th class="num">Outgoing now</th>
          <th class="num">Received</th><th class="num">Sent</th><th class="num">Packets</th></tr></thead>
        <tbody>
          @for (row of rows(); track row.collectorId + row.interfaceName) {
            <tr><td>{{ row.collectorName }}</td><td class="wrap" [title]="row.interfaceName">{{ row.description || row.interfaceName }}</td>
              <td class="num">{{ row.now ? (row.now.bitsInPerSecond | as: 'bits') : 'not running' }}</td>
              <td class="num">{{ row.now ? (row.now.bitsOutPerSecond | as: 'bits') : 'not running' }}</td>
              <td class="num">{{ row.bytesIn | as: 'bytes' }}</td><td class="num">{{ row.bytesOut | as: 'bytes' }}</td><td class="num">{{ row.packets | as: 'count' }}</td></tr>
          } @empty { <tr><td colspan="7" class="empty">No traffic in this period.</td></tr> }
        </tbody>
      </table></div>
    </section>`,
})
export class BandwidthPage {
  private readonly filters = inject(Filters);
  private readonly traffic = inject(Realtime).on('traffic');
  protected readonly formatBits = formatBits;
  protected readonly current = liveQuery<BandwidthNow[]>(() => ({ url: '/api/v1/bandwidth/current' }), { on: this.traffic });
  protected readonly history = liveQuery<BandwidthHistory>(
    () => ({ url: '/api/v1/bandwidth/history', params: this.filters.params() }), { on: this.traffic });
  protected readonly interfaces = liveQuery<InterfaceUsage[]>(
    () => ({ url: '/api/v1/statistics/interfaces', params: this.filters.params() }));

  private readonly adapters = computed(() => (this.current.data() ?? [])
    .filter((b) => this.filters.collectorId() === null || b.collectorId === this.filters.collectorId()));
  protected readonly live = inject(Live);
  protected readonly nowNote = computed(() => this.live.isLive() ? 'measured every second' : 'No collector is capturing');
  protected readonly sparkIn = computed(() => this.live.points().slice(-60).map((p) => p.bitsInPerSecond));
  protected readonly sparkOut = computed(() => this.live.points().slice(-60).map((p) => p.bitsOutPerSecond));
  protected readonly rows = computed(() => (this.interfaces.data() ?? []).map((row) => ({
    ...row, now: this.adapters().find((b) => b.collectorId === row.collectorId && b.interfaceName === row.interfaceName),
  })));
  protected readonly chart = computed(() => toTimeData(this.history.data()?.points ?? [], [
    { name: 'Incoming', color: colors.first, value: (p) => p.bitsInPerSecond },
    { name: 'Outgoing', color: colors.second, value: (p) => p.bitsOutPerSecond },
  ]));
}
