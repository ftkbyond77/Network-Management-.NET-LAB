import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Filters } from '../core/filters';
import { Live, SeenPacket } from '../core/live';
import { liveQuery } from '../core/live-query';
import { Collector } from '../core/models';
import { BarItem, BarList, TimeChart, colors, protocolColors, toTimeData } from '../shared/charts';
import { FormatPipe, formatBits, formatBytes, formatEnd } from '../shared/format';
import { Kpi, NoTraffic, PageHeader } from '../shared/ui';

@Component({
  imports: [PageHeader, Kpi, NoTraffic, BarList, TimeChart, FormatPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  template: `
    <app-page-header title="Live view" text="The network of the last five minutes, measured every second">
      @if (live.isLive()) { <span class="live"><i></i>Live</span> }
      @if ((collectors.data()?.length ?? 0) > 1) {
        <mat-form-field class="compact"><mat-label>Collector</mat-label>
          <mat-select [ngModel]="filters.collectorId() ?? 0" (ngModelChange)="filters.collectorId.set($event || null)">
            <mat-option [value]="0">All collectors</mat-option>
            @for (c of collectors.data(); track c.id) { <mat-option [value]="c.id">{{ c.name }}</mat-option> }
          </mat-select></mat-form-field>
      }
    </app-page-header>

    @if (nothingRuns() && !live.isLive()) { <app-no-traffic /> }

    <div class="grid">
      <app-kpi class="w3" label="Incoming" [value]="live.bitsIn() | as: 'bits'" [spark]="spark().in" />
      <app-kpi class="w3" label="Outgoing" [value]="live.bitsOut() | as: 'bits'" [spark]="spark().out" />
      <app-kpi class="w3" label="Packets per second" [value]="live.packetsPerSecond() | as: 'count'" [spark]="spark().packets" />
      <app-kpi class="w3" label="Active flows" [value]="live.activeFlows() | as: 'count'" note="in the last second" />

      <section class="card w8">
        <header><h2>Bandwidth</h2></header>
        <app-time-chart label="Bandwidth of every second" [data]="bandwidth()" [format]="formatBits" />
      </section>
      <section class="card w4">
        <header><h2>Programs</h2><span class="muted">in the last second</span></header>
        <app-bar-list [items]="programs()" />
      </section>
      <section class="card">
        <header><h2>Protocols</h2></header>
        <app-time-chart label="Bytes per second by protocol" kind="stack" [data]="protocols()" [format]="formatBytes" />
      </section>
    </div>

    <section class="card">
      <header><h2>Largest flows</h2><span class="muted">in the last second</span></header>
      <div class="table-wrap"><table class="data">
        <thead><tr><th>Program</th><th>From</th><th>To</th><th>Name</th><th>Protocol</th><th class="num">Packets</th><th class="num">Speed</th></tr></thead>
        <tbody>@for (f of live.flows(); track $index) {
          <tr><td>{{ f.process ?? 'Unknown' }}</td><td class="mono">{{ formatEnd(f.sourceIp, f.sourcePort) }}</td><td class="mono">{{ formatEnd(f.destinationIp, f.destinationPort) }}</td>
            <td>{{ f.remoteName }}</td><td>{{ f.protocol | as: 'words' }}</td><td class="num">{{ f.packets }}</td><td class="num">{{ f.bytes * 8 | as: 'bits' }}</td></tr>
        } @empty { <tr><td colspan="7" class="empty">{{ live.isLive() ? 'Quiet at the moment.' : 'Nothing is being captured.' }}</td></tr> }</tbody>
      </table></div>
    </section>

    <section class="card">
      <header><h2>Packets</h2><span class="muted grow">Up to 25 per second. Only headers, never the content.</span>
        <mat-form-field class="compact find"><mat-label>Show only packets with</mat-label><input matInput placeholder="443, 10.0.0.5, syn" [(ngModel)]="search"></mat-form-field>
        <button mat-stroked-button type="button" (click)="pause()">{{ frozen() ? 'Continue' : 'Pause' }}</button>
      </header>
      <div class="table-wrap packets" tabindex="0" role="region" aria-label="Packets"><table class="data">
        <thead><tr><th>Time</th><th>From</th><th>To</th><th>Protocol</th><th class="num">Bytes</th><th>Info</th></tr></thead>
        <tbody>@for (p of packets(); track p.id) {
          <tr><td class="mono">{{ time(p) }}</td><td class="mono">{{ formatEnd(p.sourceIp, p.sourcePort) }}</td><td class="mono">{{ formatEnd(p.destinationIp, p.destinationPort) }}</td>
            <td>{{ p.protocol | as: 'words' }}</td><td class="num">{{ p.length }}</td><td>{{ p.info }}</td></tr>
        } @empty { <tr><td colspan="6" class="empty">{{ search() ? 'No packet matches.' : 'No packets yet.' }}</td></tr> }</tbody>
      </table></div>
    </section>`,
  styles: `
    .packets { max-height: 420px; overflow-y: auto; }
    .packets thead th { position: sticky; top: 0; background: var(--ground); }
    .packets td { padding-block: 4px; }
    mat-form-field.find { width: 230px; }`,
})
export class LivePage {
  protected readonly live = inject(Live);
  protected readonly filters = inject(Filters);
  protected readonly formatBits = formatBits;
  protected readonly formatBytes = formatBytes;
  protected readonly formatEnd = formatEnd;
  protected readonly collectors = liveQuery<Collector[]>(() => ({ url: '/api/v1/network/collectors' }));
  protected readonly nothingRuns = computed(() => this.collectors.data()?.every((c) => !c.isRunning) ?? false);

  protected readonly spark = computed(() => {
    const last = this.live.points().slice(-60);
    return { in: last.map((p) => p.bitsInPerSecond), out: last.map((p) => p.bitsOutPerSecond), packets: last.map((p) => p.packetsPerSecond) };
  });
  protected readonly bandwidth = computed(() => toTimeData(this.live.points(), [
    { name: 'Incoming', color: colors.first, value: (p) => p.bitsInPerSecond },
    { name: 'Outgoing', color: colors.second, value: (p) => p.bitsOutPerSecond },
  ], 4000));
  protected readonly protocols = computed(() => toTimeData(this.live.points(), [
    { name: 'TCP', color: protocolColors.Tcp, value: (p) => p.tcpBytes },
    { name: 'UDP', color: protocolColors.Udp, value: (p) => p.udpBytes },
    { name: 'ICMP', color: protocolColors.Icmp, value: (p) => p.icmpBytes },
    { name: 'Other', color: protocolColors.Other, value: (p) => p.otherBytes },
  ], 4000));
  protected readonly programs = computed(() => {
    const bytes = new Map<string, number>();
    for (const flow of this.live.flows()) {
      const name = flow.process ?? 'Unknown';
      bytes.set(name, (bytes.get(name) ?? 0) + flow.bytes);
    }
    return [...bytes].sort(([, a], [, b]) => b - a).slice(0, 7)
      .map(([label, value]): BarItem => ({ label, value, text: formatBits(value * 8) }));
  });

  protected readonly search = signal('');
  /** The packets at the moment of the pause, so rows do not move while you read. */
  protected readonly frozen = signal<SeenPacket[] | null>(null);
  protected readonly packets = computed(() => {
    const text = this.search().trim().toLowerCase();
    const all = this.frozen() ?? this.live.packets();
    return (text ? all.filter((p) =>
      `${formatEnd(p.sourceIp, p.sourcePort)} ${formatEnd(p.destinationIp, p.destinationPort)} ${p.protocol} ${p.info ?? ''}`.toLowerCase().includes(text)) : all).slice(0, 150);
  });

  protected pause() {
    this.frozen.set(this.frozen() ? null : this.live.packets());
  }

  protected time(packet: SeenPacket) {
    return new Date(packet.timeUtc).toLocaleTimeString('en-GB', { hour12: false, fractionalSecondDigits: 3 } as Intl.DateTimeFormatOptions);
  }
}
