import { Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { Filters, ranges } from '../core/filters';
import { Live } from '../core/live';
import { LiveQuery, liveQuery } from '../core/live-query';
import { Collector } from '../core/models';
import { words } from './format';

const looks: Record<string, [string, string]> = {
  Online: ['good', 'check_circle'], Healthy: ['good', 'check_circle'], Passed: ['good', 'check_circle'],
  Capturing: ['good', 'sensors'], Connected: ['good', 'link'], Verified: ['good', 'verified_user'], Active: ['good', 'swap_horiz'], Handled: ['good', 'check_circle'], Success: ['good', 'check_circle'],
  Degraded: ['warn', 'warning'], Medium: ['warn', 'warning'], Attempted: ['warn', 'help'], NotVerified: ['warn', 'lock'], Starting: ['warn', 'hourglass_empty'],
  Offline: ['bad', 'cancel'], Error: ['bad', 'error'], Unhealthy: ['bad', 'error'], High: ['bad', 'error'], Failed: ['bad', 'cancel'],
  Running: ['info', 'autorenew'], Queued: ['', 'schedule'], Low: ['info', 'info'],
};

/** Colour, icon and text together, so colour alone never carries the meaning. */
@Component({
  selector: 'app-status',
  template: `<span class="badge {{ look()[0] }}"><span class="material-icons-outlined" aria-hidden="true">{{ look()[1] }}</span>{{ text() }}</span>`,
})
export class Status {
  readonly value = input.required<string>();
  protected readonly look = computed(() => looks[this.value()] ?? ['', 'radio_button_unchecked']);
  protected readonly text = computed(() => words(this.value()));
}

/** Loading and errors of a query. Shows nothing when all is well. */
@Component({
  selector: 'app-query-state',
  imports: [MatProgressBarModule, MatButtonModule],
  template: `
    @if (query().error(); as error) {
      <div class="notice bad" role="alert">
        <span class="material-icons-outlined" aria-hidden="true">error</span>
        <span class="grow">{{ error }}</span>
        <button mat-button type="button" (click)="query().refresh()">Try again</button>
      </div>
    } @else if (query().loading() && query().data() === undefined) {
      <mat-progress-bar mode="indeterminate" aria-label="Loading" />
    }`,
})
export class QueryState {
  readonly query = input.required<LiveQuery<unknown>>();
}

@Component({
  selector: 'app-range-picker',
  imports: [FormsModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule],
  template: `
    @if ((collectors.data()?.length ?? 0) > 1) {
      <mat-form-field class="compact">
        <mat-label>Collector</mat-label>
        <mat-select [ngModel]="filters.collectorId() ?? 0" (ngModelChange)="filters.collectorId.set($event || null)">
          <mat-option [value]="0">All collectors</mat-option>
          @for (c of collectors.data(); track c.id) { <mat-option [value]="c.id">{{ c.name }}</mat-option> }
        </mat-select>
      </mat-form-field>
    }
    <mat-form-field class="compact">
      <mat-label>Period</mat-label>
      <mat-select [ngModel]="picking() || filters.custom() ? 0 : filters.minutes()" (ngModelChange)="choose($event)">
        @for (r of ranges; track r.minutes) { <mat-option [value]="r.minutes">{{ r.label }}</mat-option> }
        <mat-option [value]="0">Choose dates</mat-option>
      </mat-select>
    </mat-form-field>
    @if (picking()) {
      <mat-form-field class="date"><mat-label>From</mat-label><input matInput type="datetime-local" [(ngModel)]="from"></mat-form-field>
      <mat-form-field class="date"><mat-label>To</mat-label><input matInput type="datetime-local" [(ngModel)]="to"></mat-form-field>
      <button mat-flat-button type="button" [disabled]="!valid()" (click)="apply()">Apply</button>
    }`,
  styles: `
    :host { display: flex; gap: 10px; align-items: center; flex-wrap: wrap; }
    .date { width: 210px; }
    :host ::ng-deep .date .mat-mdc-form-field-subscript-wrapper { display: none; }`,
})
export class RangePicker {
  protected readonly filters = inject(Filters);
  protected readonly ranges = ranges;
  protected readonly collectors = liveQuery<Collector[]>(() => ({ url: '/api/v1/network/collectors' }), { everyMs: 30_000 });
  protected readonly picking = signal(this.filters.custom() !== null);
  protected readonly from = signal(this.filters.custom()?.from ?? '');
  protected readonly to = signal(this.filters.custom()?.to ?? '');
  protected readonly valid = computed(() => !!this.from() && !!this.to() && this.from() < this.to());

  protected choose(minutes: number) {
    this.picking.set(minutes === 0);
    if (minutes > 0) {
      this.filters.custom.set(null);
      this.filters.minutes.set(minutes);
    }
  }

  protected apply() {
    this.filters.custom.set({ from: this.from(), to: this.to() });
  }
}

@Component({
  selector: 'app-page-header',
  imports: [RangePicker],
  template: `
    <div class="grow"><h1>{{ title() }}</h1><p class="muted">{{ text() }}</p></div>
    @if (range() && live.isLive()) { <span class="live"><i></i>Live</span> }
    <ng-content />
    @if (range()) { <app-range-picker /> }`,
  styles: `:host { display: flex; align-items: center; gap: 12px 20px; flex-wrap: wrap; } .grow { min-width: 260px; }`,
})
export class PageHeader {
  protected readonly live = inject(Live);
  readonly title = input.required<string>();
  readonly text = input.required<string>();
  readonly range = input(false);
}

/** The course of the last values, without axes: only the shape matters here. */
@Component({
  selector: 'app-sparkline',
  template: `<svg viewBox="0 0 100 28" preserveAspectRatio="none" aria-hidden="true"><path class="line" [attr.d]="line()" /></svg>`,
  styles: `
    :host { display: block; height: 28px; }
    svg { display: block; width: 100%; height: 100%; overflow: visible; }
    .line { fill: none; stroke: var(--series-1); stroke-width: 1.5; vector-effect: non-scaling-stroke; }`,
})
export class Sparkline {
  readonly values = input.required<number[]>();
  protected readonly line = computed(() => {
    const values = this.values();
    const max = Math.max(1, ...values);
    return values.map((value, i) => `${i ? 'L' : 'M'}${(100 * i / Math.max(1, values.length - 1)).toFixed(1)} ${(27 - 25 * value / max).toFixed(1)}`).join('');
  });
}

@Component({
  selector: 'app-kpi',
  imports: [Sparkline],
  template: `
    <p class="muted">{{ label() }}</p>
    <p class="value">{{ value() }}</p>
    <p class="muted note">{{ note() }}</p>
    @if ((spark()?.length ?? 0) > 1) { <app-sparkline [values]="spark()!" /> }`,
  styles: `
    :host { display: flex; flex-direction: column; gap: 4px; }
    .value { font-size: 26px; font-weight: 400; line-height: 1.3; font-variant-numeric: tabular-nums; }
    .note { font-size: 13px; min-height: 19px; }
    app-sparkline { margin-top: 6px; }`,
  host: { class: 'card' },
})
export class Kpi {
  readonly label = input.required<string>();
  readonly value = input.required<string>();
  readonly note = input('');
  readonly spark = input<number[]>();
}

/** Shown until real traffic arrives. Nothing here is ever made up. */
@Component({
  selector: 'app-no-traffic',
  template: `
    <section class="card start">
      <span class="material-icons-outlined" aria-hidden="true">sensors_off</span>
      <div class="stack">
        <div><h2>No collector is capturing</h2><p class="muted">This platform shows only real traffic. A small program on the computer that you want to watch reads it.</p></div>
        <ol>
          <li>Open PowerShell in the project folder and run <code>deploy\scripts\start.ps1</code></li>
          <li>On <a routerLink="/interfaces">Network interfaces</a>, choose the adapter with your IP address and select <strong>Start capture</strong>. Later the button at the top of every page is enough.</li>
        </ol>
      </div>
    </section>`,
  imports: [RouterLink],
  styles: `
    .start { display: flex; gap: 18px; }
    .start > .material-icons-outlined { font-size: 34px; color: var(--ink-2); }
    ol { margin: 0; padding-left: 20px; display: grid; gap: 6px; }`,
})
export class NoTraffic {}
