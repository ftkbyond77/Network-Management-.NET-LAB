import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Actions } from '../core/actions';
import { Auth } from '../core/auth';
import { Capture, Outcome, usualAdapter } from '../core/capture';
import { Collector } from '../core/models';
import { FormatPipe } from '../shared/format';
import { NoTraffic, PageHeader, QueryState, Status } from '../shared/ui';

@Component({
  imports: [NoTraffic, PageHeader, QueryState, Status, FormatPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  template: `
    <app-page-header title="Network interfaces" text="Choose which adapter each collector listens to" />
    <app-query-state [query]="collectors" />

    @for (c of collectors.data(); track c.id) {
      <section class="card stack">
        <header class="row">
          <div class="grow"><h2>{{ c.name }}</h2>
            <p class="muted">Captures packets on {{ c.machineName }}, last seen {{ c.lastSeenUtc | as: 'time' }}</p></div>
          <app-status [value]="status(c)" />
        </header>

        @if (c.lastError) { <p class="notice bad" role="alert">{{ c.lastError }}</p> }

        @if (auth.isOperator()) {
          <form class="row" (ngSubmit)="start(c)">
            <mat-form-field class="adapter compact"><mat-label>Adapter</mat-label>
              <mat-select name="adapter" [ngModel]="adapter(c)" (ngModelChange)="choice.set({ id: c.id, name: $event })">
                @for (i of c.interfaces; track i.name) { <mat-option [value]="i.name">{{ i.description || i.name }}</mat-option> }
              </mat-select></mat-form-field>
            <mat-form-field class="filter compact"><mat-label>Capture filter (optional)</mat-label>
              <input matInput name="filter" placeholder="tcp port 443" [ngModel]="filter() ?? c.filter ?? ''" (ngModelChange)="filter.set($event)"></mat-form-field>
            <button mat-flat-button type="submit" [disabled]="!c.isOnline || !adapter(c) || capture.busy()">{{ c.shouldRun ? 'Apply' : 'Start capture' }}</button>
            @if (c.shouldRun) { <button mat-stroked-button type="button" [disabled]="capture.busy()" (click)="stop(c)">Stop capture</button> }
          </form>
        }

        <div class="table-wrap"><table class="data">
          <thead><tr><th>Adapter</th><th>Addresses</th><th>State</th></tr></thead>
          <tbody>
            @for (i of c.interfaces; track i.name) {
              <tr><td [title]="i.name">{{ i.description || i.name }}</td><td class="mono wrap">{{ i.addresses.join(', ') || 'none' }}</td>
                <td><app-status [value]="c.isRunning && c.runningInterface === i.name ? 'Capturing' : i.isUp ? 'Connected' : 'Disconnected'" /></td></tr>
            }
          </tbody>
        </table></div>
      </section>
    } @empty {
      @if (!collectors.loading()) {
        <app-no-traffic />
      }
    }`,
  styles: `mat-form-field.adapter { width: 340px; } mat-form-field.filter { width: 240px; } form { margin-bottom: 4px; }`,
})
export class InterfacesPage {
  protected readonly auth = inject(Auth);
  private readonly actions = inject(Actions);
  protected readonly capture = inject(Capture);
  protected readonly collectors = this.capture.query;
  protected readonly choice = signal<{ id: number; name: string } | null>(null);
  protected readonly filter = signal<string | null>(null);

  protected adapter(c: Collector) {
    const choice = this.choice();
    return choice?.id === c.id ? choice.name : usualAdapter(c);
  }

  protected status(c: Collector) {
    if (!c.isOnline) return 'Offline';
    if (c.isRunning) return 'Capturing';
    return c.shouldRun ? c.lastError ? 'Error' : 'Starting' : 'Stopped';
  }

  protected async start(c: Collector) {
    const adapter = this.adapter(c);
    if (adapter) this.show(await this.capture.start(c, adapter, this.filter() ?? c.filter));
  }

  protected async stop(c: Collector) {
    this.show(await this.capture.stop(c));
  }

  private show(outcome: Outcome) {
    this.actions.show(outcome.message, outcome.ok ? 4000 : 8000);
  }
}
