import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { liveQuery } from '../core/live-query';
import { SystemHealth, SystemMetrics } from '../core/models';
import { Realtime } from '../core/realtime';
import { TimeChart, colors, toTimeData } from '../shared/charts';
import { FormatPipe, formatCount, formatDuration, parseTimeSpan } from '../shared/format';
import { Kpi, PageHeader, QueryState, Status } from '../shared/ui';

@Component({
  imports: [PageHeader, QueryState, Status, Kpi, TimeChart, FormatPipe],
  template: `
    <app-page-header title="System monitoring" text="The health of this platform itself" />
    <app-query-state [query]="health" />
    @if (metrics.data(); as m) {
      <div class="grid">
        <app-kpi class="w3" label="Running for" [value]="uptime()" [note]="'Version ' + m.version + ', ' + m.environment" />
        <app-kpi class="w3" label="Memory" [value]="formatCount(m.memoryMb) + ' MB'" note="used by the server program" />
        <app-kpi class="w3" label="Processor time" [value]="m.cpuSeconds | as: 'duration'" [note]="cpuNote()" />
        <app-kpi class="w3" label="Threads" [value]="m.threads.toString()" />
      </div>
    }
    <div class="grid">
      <section class="card w6"><header><h2>Processor</h2></header>
        <app-time-chart label="Processor use of the server program" [data]="cpuChart()" [format]="percent" /></section>
      <section class="card w6"><header><h2>Memory</h2></header>
        <app-time-chart label="Memory of the server program" [data]="memoryChart()" [format]="mb" /></section>
    </div>
    <p class="muted">Measured every 2 seconds while this page is open. 100% is one processor core.</p>
    <section class="card">
      <header><h2>Checks</h2></header>
      <div class="table-wrap"><table class="data">
        <thead><tr><th>Part</th><th>Status</th><th>Detail</th><th class="num">Check took</th></tr></thead>
        <tbody>
          @for (c of health.data()?.checks; track c.name) {
            <tr><td>{{ c.name | as: 'words' }}</td><td><app-status [value]="c.status" /></td><td class="wrap">{{ c.description }}</td><td class="num">{{ c.durationMs.toFixed(1) }} ms</td></tr>
          }
          <tr><td>Live updates</td><td><app-status [value]="realtime.connected() ? 'Healthy' : 'Degraded'" /></td>
            <td class="wrap">{{ realtime.connected() ? 'This browser receives changes at once.' : 'This browser checks for changes every few seconds.' }}</td><td></td></tr>
        </tbody>
      </table></div>
    </section>`,
})
export class SystemPage {
  protected readonly realtime = inject(Realtime);
  protected readonly formatCount = formatCount;
  protected readonly health = liveQuery<SystemHealth>(() => ({ url: '/api/v1/system/health' }));
  protected readonly metrics = liveQuery<SystemMetrics>(() => ({ url: '/api/v1/system/metrics' }), { everyMs: 2000 });
  protected readonly percent = (value: number) => `${value.toFixed(value < 10 ? 1 : 0)}%`;
  protected readonly mb = (value: number) => `${formatCount(value)} MB`;
  private readonly samples = signal<{ timeUtc: string; cpuSeconds: number; memoryMb: number; cpu: number | null }[]>([]);
  protected readonly cpuChart = computed(() => toTimeData(this.samples().filter((s) => s.cpu !== null),
    [{ name: 'Processor', color: colors.first, value: (s) => s.cpu ?? 0 }], 10_000));
  protected readonly memoryChart = computed(() => toTimeData(this.samples().length > 1 ? this.samples() : [],
    [{ name: 'Memory', color: colors.first, value: (s) => s.memoryMb }], 10_000));

  constructor() {
    effect(() => {
      const now = this.metrics.data();
      if (!now) return;
      untracked(() => this.samples.update((all) => {
        const before = all.at(-1);
        const elapsed = before ? (Date.now() - Date.parse(before.timeUtc)) / 1000 : 0;
        // The counter only grows. After a restart of the server it begins at zero again.
        const cpu = before && elapsed > 0.5 && now.cpuSeconds >= before.cpuSeconds ? 100 * (now.cpuSeconds - before.cpuSeconds) / elapsed : null;
        return [...all, { timeUtc: new Date().toISOString(), cpuSeconds: now.cpuSeconds, memoryMb: now.memoryMb, cpu }].slice(-300);
      }));
    });
  }

  private readonly seconds = computed(() => parseTimeSpan(this.metrics.data()?.uptime ?? ''));
  protected readonly uptime = computed(() => formatDuration(this.seconds()));
  protected readonly cpuNote = computed(() =>
    `${(100 * (this.metrics.data()?.cpuSeconds ?? 0) / Math.max(1, this.seconds())).toFixed(1)}% of one core on average`);
}
