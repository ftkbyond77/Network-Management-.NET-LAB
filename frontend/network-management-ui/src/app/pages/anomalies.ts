import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatPaginatorModule } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { Actions } from '../core/actions';
import { Auth } from '../core/auth';
import { liveQuery } from '../core/live-query';
import { Anomaly, Collector, Paged } from '../core/models';
import { Realtime } from '../core/realtime';
import { FormatPipe, words } from '../shared/format';
import { PageHeader, QueryState, Status } from '../shared/ui';

@Component({
  imports: [PageHeader, QueryState, Status, FormatPipe, FormsModule, MatButtonModule, MatSelectModule, MatPaginatorModule],
  template: `
    <app-page-header title="Anomaly detection" text="Unusual traffic worth a look. A finding is a hint, not proof of an attack." />
    <section class="card">
      <header>
        <mat-form-field class="compact"><mat-label>Show</mat-label><mat-select [(ngModel)]="onlyOpen">
          <mat-option [value]="true">Open</mat-option><mat-option [value]="false">Open and handled</mat-option></mat-select></mat-form-field>
        <mat-form-field class="compact"><mat-label>Severity</mat-label><mat-select [(ngModel)]="severity">
          <mat-option value="">All</mat-option><mat-option value="High">High</mat-option><mat-option value="Medium">Medium</mat-option><mat-option value="Low">Low</mat-option></mat-select></mat-form-field>
        <mat-form-field class="compact type"><mat-label>Type</mat-label><mat-select [(ngModel)]="type">
          <mat-option value="">All</mat-option>@for (t of types; track t) { <mat-option [value]="t">{{ t | as: 'words' }}</mat-option> }</mat-select></mat-form-field>
        @if ((collectors.data()?.length ?? 0) > 1) {
          <mat-form-field class="compact"><mat-label>Collector</mat-label><mat-select [(ngModel)]="collectorId">
            <mat-option value="">All</mat-option>@for (c of collectors.data(); track c.id) { <mat-option [value]="c.id">{{ c.name }}</mat-option> }</mat-select></mat-form-field>
        }
      </header>
      <app-query-state [query]="anomalies" />
      <div class="table-wrap"><table class="data">
        <thead><tr><th>Time</th><th>Collector</th><th>Severity</th><th>Type</th><th>What happened</th><th class="num">Measured</th><th class="num">Limit</th><th class="num">Confidence</th><th></th></tr></thead>
        <tbody>
          @for (a of anomalies.data()?.items; track a.id) {
            <tr><td>{{ a.timeUtc | as: 'time' }}</td><td>{{ names().get(a.collectorId) }}</td><td><app-status [value]="a.severity" /></td><td>{{ a.type | as: 'words' }}</td><td class="wrap">{{ a.explanation }}</td>
              <td class="num" [title]="a.metric">{{ round(a.value) }}</td><td class="num" [title]="a.metric">{{ round(a.threshold) }}</td>
              <td class="num">{{ a.confidence === null ? 'fixed limit' : (a.confidence * 100).toFixed(0) + '%' }}</td>
              <td>@if (a.acknowledgedBy) { Handled by {{ a.acknowledgedBy }} } @else if (auth.isOperator()) {
                <button mat-button type="button" [disabled]="actions.busy()" (click)="acknowledge(a)">Mark as handled</button> }</td></tr>
          } @empty { <tr><td colspan="9" class="empty">Nothing unusual found.</td></tr> }
        </tbody>
      </table></div>
      <mat-paginator [length]="anomalies.data()?.totalCount ?? 0" [pageIndex]="page() - 1" [pageSize]="25" hidePageSize
                     (page)="page.set($event.pageIndex + 1)" aria-label="Pages of anomalies" />
    </section>`,
  styles: `mat-form-field.type { width: 230px; }`,
})
export class AnomaliesPage {
  protected readonly auth = inject(Auth);
  protected readonly actions = inject(Actions);
  protected readonly types = ['TrafficSpike', 'HighBandwidth', 'PortScan', 'ConnectionFrequency', 'UnansweredConnections', 'ProtocolDistribution'];
  protected readonly onlyOpen = signal(true);
  protected readonly severity = signal('');
  protected readonly type = signal('');
  protected readonly collectorId = signal<number | ''>('');
  protected readonly collectors = liveQuery<Collector[]>(() => ({ url: '/api/v1/network/collectors' }), { everyMs: 0 });
  protected readonly names = computed(() => new Map(this.collectors.data()?.map((c) => [c.id, c.name])));
  private readonly params = computed(() => ({
    onlyOpen: this.onlyOpen(), severity: this.severity(), type: this.type(), collectorId: this.collectorId(),
  }));
  protected readonly page = linkedSignal({ source: this.params, computation: () => 1 });
  protected readonly anomalies = liveQuery<Paged<Anomaly>>(
    () => ({ url: '/api/v1/anomalies', params: { ...this.params(), page: this.page() } }), { on: inject(Realtime).on('anomaly') });

  protected round(value: number) {
    return value.toLocaleString('en-US', { maximumFractionDigits: 1 });
  }

  protected async acknowledge(anomaly: Anomaly) {
    await this.actions.send('POST', `/api/v1/anomalies/${anomaly.id}/acknowledge`, null, `${words(anomaly.type)} marked as handled.`);
    this.anomalies.refresh();
  }
}
