import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Actions } from '../core/actions';
import { Auth } from '../core/auth';
import { liveQuery } from '../core/live-query';
import { Device, DeviceCheck } from '../core/models';
import { Realtime } from '../core/realtime';
import { TimeChart, colors } from '../shared/charts';
import { FormatPipe } from '../shared/format';
import { PageHeader, QueryState, Status } from '../shared/ui';

@Component({
  imports: [PageHeader, QueryState, Status, TimeChart, FormatPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <app-page-header title="Devices" text="Devices the server pings regularly. Some devices ignore ping and look offline although they work." />
    <app-query-state [query]="devices" />

    <section class="card table-wrap"><table class="data">
      <thead><tr><th>Name</th><th>IP address</th><th>Type</th><th>Status</th><th class="num">Response time</th><th>Last check</th><th></th></tr></thead>
      <tbody>
        @for (d of devices.data(); track d.id) {
          <tr [class.selected]="selected()?.id === d.id">
            <td>{{ d.name }}</td><td class="mono">{{ d.ipAddress }}</td><td>{{ d.deviceType }}</td><td><app-status [value]="d.status" /></td>
            <td class="num">{{ d.lastRoundTripMs === null ? '' : d.lastRoundTripMs + ' ms' }}</td><td>{{ d.lastCheckedUtc | as: 'time' }}</td>
            <td><button mat-button type="button" (click)="selectedId.set(d.id)">History</button>
              @if (auth.isOperator()) { <button mat-button type="button" (click)="remove(d)">Delete</button> }</td>
          </tr>
        } @empty { <tr><td colspan="7" class="empty">No devices yet.</td></tr> }
      </tbody>
    </table></section>

    @if (selected(); as d) {
      <section class="card">
        <header><h2>Response time of {{ d.name }}, last hour</h2></header>
        <app-query-state [query]="history" />
        <app-time-chart [label]="'Response time of ' + d.name" [data]="historyData()" [format]="ms" />
        <p class="muted">The line breaks where the device did not answer.</p>
      </section>
    }

    @if (auth.isOperator()) {
      <section class="card">
        <header><h2>Add a device</h2></header>
        <form class="row" (ngSubmit)="add()">
          <mat-form-field class="compact"><mat-label>Name</mat-label><input matInput name="name" required maxlength="100" [(ngModel)]="name"></mat-form-field>
          <mat-form-field class="compact"><mat-label>IP address</mat-label><input matInput name="ip" required placeholder="192.168.1.10" [(ngModel)]="ip"></mat-form-field>
          <mat-form-field class="compact"><mat-label>Type</mat-label><input matInput name="type" required maxlength="50" placeholder="Router" [(ngModel)]="type"></mat-form-field>
          <button mat-flat-button type="submit" [disabled]="!name() || !ip() || !type() || actions.busy()">Add device</button>
        </form>
      </section>
    }`,
})
export class DevicesPage {
  protected readonly auth = inject(Auth);
  protected readonly actions = inject(Actions);
  private readonly checked = inject(Realtime).on('devices');
  protected readonly devices = liveQuery<Device[]>(() => ({ url: '/api/v1/devices' }), { on: this.checked });

  protected readonly selectedId = signal<number | null>(null);
  protected readonly selected = computed(() => this.devices.data()?.find((d) => d.id === this.selectedId()));
  protected readonly history = liveQuery<DeviceCheck[]>(
    () => this.selectedId() === null ? null : { url: `/api/v1/devices/${this.selectedId()}/history` }, { on: this.checked });
  protected readonly historyData = computed(() => ({
    times: (this.history.data() ?? []).map((c) => c.timeUtc),
    series: [{ name: 'Response time', color: colors.first, values: (this.history.data() ?? []).map((c) => c.roundTripMs) }],
  }));
  protected readonly ms = (value: number) => `${value} ms`;

  protected readonly name = signal('');
  protected readonly ip = signal('');
  protected readonly type = signal('');

  protected async add() {
    const added = await this.actions.send('POST', '/api/v1/devices',
      { name: this.name(), ipAddress: this.ip().trim(), deviceType: this.type() }, 'Device added.');
    if (!added) return;
    this.name.set('');
    this.ip.set('');
    this.type.set('');
    this.devices.refresh();
  }

  protected async remove(device: Device) {
    if (!confirm(`Delete ${device.name} and its history? This cannot be undone.`)) return;
    await this.actions.send('DELETE', `/api/v1/devices/${device.id}`, null, 'Device deleted.');
    this.devices.refresh();
  }
}
