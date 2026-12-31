import { Component, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule } from '@angular/material/paginator';
import { Filters } from '../core/filters';
import { liveQuery } from '../core/live-query';
import { Connection, ConnectionPoint, OsSocket, Paged } from '../core/models';
import { TimeChart, colors, toTimeData } from '../shared/charts';
import { FormatPipe, formatCount, formatEnd } from '../shared/format';
import { PageHeader, QueryState, Status } from '../shared/ui';

@Component({
  imports: [PageHeader, QueryState, Status, TimeChart, FormatPipe, FormsModule, MatButtonToggleModule, MatFormFieldModule, MatInputModule, MatPaginatorModule],
  template: `
    <app-page-header title="Connections" text="Conversations between two addresses" [range]="true" />

    <section class="card">
      <header><h2>New connections</h2></header>
      <app-query-state [query]="frequency" />
      <app-time-chart label="New connections over time" kind="bar" [data]="chart()" [format]="formatCount" />
    </section>

    <section class="card">
      <header>
        <mat-button-toggle-group [(ngModel)]="view" aria-label="Which connections" hideSingleSelectionIndicator>
          <mat-button-toggle value="active">Open now</mat-button-toggle>
          <mat-button-toggle value="history">All</mat-button-toggle>
          <mat-button-toggle value="sockets">From the computer</mat-button-toggle>
        </mat-button-toggle-group>
        <span class="grow"></span>
        @if (view() !== 'sockets') {
          <mat-form-field class="compact"><mat-label>IP address</mat-label><input matInput [ngModel]="ipFilter()" (change)="ipFilter.set(value($event))"></mat-form-field>
          <mat-form-field class="compact"><mat-label>Port</mat-label><input matInput type="number" min="0" max="65535" [ngModel]="portFilter()" (change)="portFilter.set(value($event))"></mat-form-field>
        }
      </header>

      @if (view() === 'sockets') {
        <p class="muted">TCP connections as the operating system of the collector reports them. This also shows connections without recent packets.
          "Listening" means that a program waits for connections: every such port is a door into the computer, so you should recognise each one.</p>
        <mat-button-toggle-group class="kind" [(ngModel)]="socketKind" aria-label="Which sockets" hideSingleSelectionIndicator>
          <mat-button-toggle value="open">Connected</mat-button-toggle><mat-button-toggle value="listen">Listening ports</mat-button-toggle></mat-button-toggle-group>
        <app-query-state [query]="sockets" />
        <div class="table-wrap"><table class="data">
          <thead><tr><th>Collector</th><th>Program</th><th>Local</th><th>Remote</th><th>State</th></tr></thead>
          <tbody>
            @for (s of socketRows(); track $index) {
              <tr><td>{{ s.collector }}</td><td>{{ s.process ?? 'Unknown' }}</td><td class="mono">{{ formatEnd(s.localAddress, s.localPort) }}</td><td class="mono">{{ s.remoteAddress ? formatEnd(s.remoteAddress, s.remotePort) : '' }}</td><td>{{ s.state === 'Listen' ? listens(s.localAddress) : (s.state | as: 'words') }}</td></tr>
            } @empty { <tr><td colspan="5" class="empty">No collector has reported any.</td></tr> }
          </tbody>
        </table></div>
      } @else {
        <app-query-state [query]="connections" />
        <div class="table-wrap"><table class="data">
          <thead><tr><th>Program</th><th>Client</th><th>Server</th><th>Server name</th><th>Protocol</th><th>State</th>
            <th><button class="sort" type="button" (click)="sort.set('started')">Started {{ sort() === 'started' ? '▾' : '' }}</button></th>
            <th><button class="sort" type="button" (click)="sort.set('')">Last packet {{ sort() === '' ? '▾' : '' }}</button></th><th class="num">Duration</th>
            <th class="num"><button class="sort" type="button" (click)="sort.set('bytes')">Size {{ sort() === 'bytes' ? '▾' : '' }}</button></th></tr></thead>
          <tbody>
            @for (c of connections.data()?.items; track c.id) {
              <tr><td>{{ c.process }}</td><td class="mono">{{ formatEnd(c.clientIp, c.clientPort) }}</td><td class="mono">{{ formatEnd(c.serverIp, c.serverPort) }}</td><td>{{ c.serverName }}</td><td>{{ c.protocol | as: 'words' }}</td>
                <td><app-status [value]="c.state" /></td><td>{{ c.firstSeenUtc | as: 'time' }}</td><td>{{ c.lastSeenUtc | as: 'time' }}</td>
                <td class="num">{{ c.durationSeconds | as: 'duration' }}</td><td class="num">{{ c.bytesToServer + c.bytesToClient | as: 'bytes' }}</td></tr>
            } @empty { <tr><td colspan="10" class="empty">No connections match.</td></tr> }
          </tbody>
        </table></div>
        <mat-paginator [length]="connections.data()?.totalCount ?? 0" [pageIndex]="page() - 1" [pageSize]="25" hidePageSize
                       (page)="page.set($event.pageIndex + 1)" aria-label="Pages of connections" />
      }
    </section>`,
  styles: `.kind { margin: 12px 0; }`,
})
export class ConnectionsPage {
  /** From the search box, through the address of the page. */
  readonly ip = input<string>();
  readonly port = input<string>();

  private readonly filters = inject(Filters);
  protected readonly formatCount = formatCount;
  protected readonly formatEnd = formatEnd;
  protected readonly socketKind = signal<'open' | 'listen'>('open');
  protected readonly ipFilter = linkedSignal(() => this.ip() ?? '');
  protected readonly portFilter = linkedSignal(() => this.port() ?? '');
  protected readonly view = linkedSignal<'active' | 'history' | 'sockets'>(() => this.ip() || this.port() ? 'history' : 'active');
  protected readonly sort = signal('');
  private readonly params = computed(() => ({
    ...this.filters.params(), ip: this.ipFilter(), port: this.portFilter(), sort: this.sort(),
  }));
  protected readonly page = linkedSignal({ source: () => [this.params(), this.view()], computation: () => 1 });

  protected readonly frequency = liveQuery<ConnectionPoint[]>(
    () => ({ url: '/api/v1/connections/frequency', params: this.filters.params() }));
  protected readonly connections = liveQuery<Paged<Connection>>(() => this.view() === 'sockets' ? null
    : { url: `/api/v1/connections/${this.view()}`, params: { ...this.params(), page: this.page() } });
  protected readonly sockets = liveQuery<Record<string, OsSocket[]>>(
    () => this.view() === 'sockets' ? { url: '/api/v1/connections/sockets' } : null);

  protected readonly socketRows = computed(() => Object.entries(this.sockets.data() ?? {})
    .flatMap(([collector, rows]) => rows.map((row) => ({ collector, ...row })))
    .filter((row) => (row.state === 'Listen') === (this.socketKind() === 'listen')));
  protected readonly chart = computed(() => toTimeData(this.frequency.data() ?? [], [
    { name: 'New connections', color: colors.first, value: (p) => p.newConnections },
  ]));

  /** Whether other computers can reach the port, as far as the address tells. A firewall can still block it. */
  protected listens(address: string) {
    return /^(127\.|::1$)/.test(address) ? 'Listening, this computer only' : 'Listening to the network';
  }

  protected value(event: Event) {
    return (event.target as HTMLInputElement).value.trim();
  }
}
