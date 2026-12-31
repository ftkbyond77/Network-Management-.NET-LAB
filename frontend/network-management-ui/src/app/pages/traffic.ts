import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { Filters } from '../core/filters';
import { liveQuery } from '../core/live-query';
import { Flow, Paged, TrafficPoint } from '../core/models';
import { TimeChart, protocolColors, toTimeData } from '../shared/charts';
import { FormatPipe, formatBytes, formatEnd } from '../shared/format';
import { PageHeader, QueryState } from '../shared/ui';

@Component({
  imports: [PageHeader, QueryState, TimeChart, FormatPipe, FormsModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatPaginatorModule],
  template: `
    <app-page-header title="Traffic monitor" text="Traffic by protocol, and who talked to whom" [range]="true" />

    <section class="card row">
      <mat-form-field class="compact"><mat-label>IP address</mat-label><input matInput [ngModel]="ip()" (change)="ip.set(value($event))"></mat-form-field>
      <mat-form-field class="compact"><mat-label>Port</mat-label><input matInput type="number" min="0" max="65535" [ngModel]="port()" (change)="port.set(value($event))"></mat-form-field>
      <mat-form-field class="compact"><mat-label>Protocol</mat-label>
        <mat-select [(ngModel)]="protocol">
          <mat-option value="">All protocols</mat-option>
          <mat-option value="Tcp">TCP</mat-option><mat-option value="Udp">UDP</mat-option>
          <mat-option value="Icmp">ICMP</mat-option><mat-option value="Other">Other</mat-option>
        </mat-select></mat-form-field>
    </section>

    <section class="card">
      <header><h2>Traffic by protocol</h2></header>
      <app-query-state [query]="history" />
      <app-time-chart label="Traffic by protocol over time" kind="stack" [data]="chart()" [format]="formatBytes" />
    </section>

    <section class="card">
      <header><h2>Flows</h2><span class="muted">One line per direction and few seconds. Packet contents are never stored.</span></header>
      <app-query-state [query]="flows" />
      <div class="table-wrap"><table class="data">
        <thead><tr>
          <th><button class="sort" type="button" (click)="sort.set('')">Time {{ sort() === '' ? '▾' : '' }}</button></th><th>Program</th><th>From</th><th>To</th><th>Protocol</th>
          <th class="num"><button class="sort" type="button" (click)="sort.set('packets')">Packets {{ sort() === 'packets' ? '▾' : '' }}</button></th>
          <th class="num"><button class="sort" type="button" (click)="sort.set('bytes')">Size {{ sort() === 'bytes' ? '▾' : '' }}</button></th></tr></thead>
        <tbody>
          @for (f of flows.data()?.items; track $index) {
            <tr><td>{{ f.timeUtc | as: 'time' }}</td><td>{{ f.process }}</td><td class="mono">{{ formatEnd(f.sourceIp, f.sourcePort) }}</td>
              <td class="mono">{{ formatEnd(f.destinationIp, f.destinationPort) }}</td><td>{{ f.protocol | as: 'words' }}</td>
              <td class="num">{{ f.packets | as: 'count' }}</td><td class="num">{{ f.bytes | as: 'bytes' }}</td></tr>
          } @empty { <tr><td colspan="7" class="empty">No flows match.</td></tr> }
        </tbody>
      </table></div>
      <mat-paginator [length]="flows.data()?.totalCount ?? 0" [pageIndex]="page() - 1" [pageSize]="25" hidePageSize
                     (page)="page.set($event.pageIndex + 1)" aria-label="Pages of flows" />
    </section>`,
})
export class TrafficPage {
  private readonly filters = inject(Filters);
  protected readonly formatBytes = formatBytes;
  protected readonly formatEnd = formatEnd;
  protected readonly ip = signal('');
  protected readonly port = signal('');
  protected readonly protocol = signal('');
  protected readonly sort = signal('');
  private readonly params = computed(() => ({
    ...this.filters.params(), ip: this.ip(), port: this.port(), protocol: this.protocol(),
  }));
  /** Goes back to the first page when a filter changes. */
  protected readonly page = linkedSignal({ source: () => [this.params(), this.sort()], computation: () => 1 });

  protected readonly history = liveQuery<TrafficPoint[]>(() => ({ url: '/api/v1/traffic/history', params: this.params() }));
  protected readonly flows = liveQuery<Paged<Flow>>(
    () => ({ url: '/api/v1/traffic/flows', params: { ...this.params(), page: this.page(), sort: this.sort() } }));

  protected readonly chart = computed(() => toTimeData(this.history.data() ?? [], [
    { name: 'TCP', color: protocolColors.Tcp, value: (p) => p.tcpBytes },
    { name: 'UDP', color: protocolColors.Udp, value: (p) => p.udpBytes },
    { name: 'ICMP', color: protocolColors.Icmp, value: (p) => p.icmpBytes },
    { name: 'Other', color: protocolColors.Other, value: (p) => p.otherBytes },
  ]));

  protected value(event: Event) {
    return (event.target as HTMLInputElement).value.trim();
  }
}
