import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Actions } from '../core/actions';
import { Auth } from '../core/auth';
import { liveQuery } from '../core/live-query';
import { Paged, SecurityTest, TestTarget } from '../core/models';
import { Realtime } from '../core/realtime';
import { FormatPipe } from '../shared/format';
import { PageHeader, QueryState, Status } from '../shared/ui';

/** What a test does, and how to read its result. */
const explanations: Record<string, { does: string; reads: string }> = {
  Ping: { does: 'Sends 4 small packets (ICMP echo) and waits for each answer.', reads: 'No answer does not prove that the target is off: many firewalls drop pings.' },
  Latency: { does: 'Sends 20 pings and reports median, jitter and loss.', reads: 'Below 30 ms feels instant. Jitter above 30 ms or loss above 1% disturbs calls and games.' },
  TcpConnection: { does: 'Opens one TCP connection to the first listed port and closes it.', reads: '"Refused" means the computer answered but no program listens. No answer usually means a firewall.' },
  PortReachability: { does: 'Tries the ports listed for this target, one at a time.', reads: 'Every open port is a program that others can talk to. Close those that nobody needs.' },
  DnsResolution: { does: 'Looks up addresses, mail servers, name servers and the records that protect e-mail.', reads: 'Missing SPF or DMARC makes it easier to send forged e-mail in the name of the domain.' },
  HttpAvailability: { does: 'Requests one page and checks the answer.', reads: '2xx and 3xx are fine, 4xx is a wrong request, 5xx is a problem on the server.' },
  TlsCertificate: { does: 'Connects with every TLS version and reads the certificate.', reads: 'TLS 1.0 and 1.1 should be refused. Renew the certificate before its last weeks.' },
  SecurityHeaders: { does: 'Requests one page and checks the headers that tell browsers how to protect visitors.', reads: 'A missing header is not a hole by itself, but a safety net that is not there.' },
  Throughput: { does: 'Downloads up to 100 MB for up to 10 seconds.', reads: 'The slowest part between both ends decides. Compare several runs.' },
  TrafficGeneration: { does: 'Sends a small, steady stream of requests for 15 seconds.', reads: 'Watch it arrive in Live view. The rate is far too low to disturb a server.' },
  PacketCapture: { does: 'Checks that packets from your collectors really arrive.', reads: 'Fails when no collector is capturing.' },
};

@Component({
  imports: [
    PageHeader, QueryState, Status, FormatPipe, FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatInputModule,
    MatSelectModule, MatProgressBarModule, MatPaginatorModule,
  ],
  template: `
    <app-page-header title="Security testing" text="Small, safe tests of your own servers and domains" />

    <div class="grid">
      <section class="card w4">
        <header><h2>New test</h2></header>
        <app-query-state [query]="targets" />
        @if (!auth.isOperator()) {
          <p class="muted">Your role can read results but not start tests.</p>
        } @else if (targets.data()?.length === 0) {
          <p class="muted">There is no target yet. Add one below.</p>
        } @else {
          <form class="stack" (ngSubmit)="start()">
            <mat-form-field class="field"><mat-label>Target</mat-label>
              <mat-select name="target" [(ngModel)]="targetName">
                @for (t of targets.data(); track t.name) { <mat-option [value]="t.name">{{ t.name }}</mat-option> }
              </mat-select><mat-hint>{{ target()?.description || target()?.host }}</mat-hint></mat-form-field>
            <mat-form-field class="field"><mat-label>Test</mat-label>
              <mat-select name="type" [(ngModel)]="type">
                @for (t of target()?.availableTests; track t) { <mat-option [value]="t">{{ t | as: 'words' }}</mat-option> }
                @for (t of target()?.lockedTests; track t) { <mat-option [value]="t" disabled>{{ t | as: 'words' }} (prove ownership first)</mat-option> }
              </mat-select></mat-form-field>
            @if (explanations[type()]; as e) {
              <dl class="facts about"><dt>Does</dt><dd>{{ e.does }}</dd><dt>Reading it</dt><dd>{{ e.reads }}</dd></dl>
            }
            <button mat-flat-button type="submit" [disabled]="!target() || !type() || actions.busy()">Start test</button>
          </form>
        }
      </section>

      <section class="card w8">
        @if (test.data(); as t) {
          <header>
            <h2 class="grow">{{ t.type | as: 'words' }} on {{ t.targetName }}</h2><app-status [value]="t.status" />
            @if (isBusy() && auth.isOperator()) { <button mat-stroked-button type="button" (click)="cancel(t)">Cancel test</button> }
            @if (!isBusy()) { <a mat-stroked-button [href]="'/api/v1/security/scans/' + t.id + '/report'" download>Download report</a> }
          </header>
          @if (isBusy()) { <mat-progress-bar mode="indeterminate" aria-label="Test in progress" /> }
          @if (t.summary) { <p class="summary">{{ t.summary }}</p> }
          <p class="muted">Started by {{ t.requestedBy }} at {{ t.createdUtc | as: 'time' }}@if (t.targetAddress) {, address {{ t.targetAddress }}}</p>
          <div class="table-wrap log" tabindex="0" role="region" aria-label="Steps of the test"><table class="data">
            <thead><tr><th>Step</th><th>Result</th><th class="num">Duration</th><th>Detail and meaning</th></tr></thead>
            <tbody>@for (r of t.results; track r.id) {
              <tr><td [title]="r.timeUtc | as: 'time'">{{ r.step }}</td><td><app-status [value]="r.success ? 'Success' : 'Failed'" /></td>
                <td class="num">{{ r.durationMs === null ? '' : r.durationMs.toFixed(1) + ' ms' }}</td>
                <td class="wrap">{{ r.detail }}@if (r.advice) { <p class="muted">{{ r.advice }}</p> }</td></tr>
            }</tbody>
          </table></div>
        } @else { <p class="empty">Start a test, or choose one from the history to see its steps.</p> }
      </section>
    </div>

    <section class="card stack">
      <header><h2>Targets</h2><span class="muted">Test only what belongs to you or what you may test.</span></header>
      <div class="table-wrap"><table class="data">
        <thead><tr><th>Name</th><th>Host</th><th>Ports</th><th>Kind</th><th>Permission</th><th></th></tr></thead>
        <tbody>@for (t of targets.data(); track t.name) {
          <tr [class.selected]="t.id !== null && t.id === proofId()"><td>{{ t.name }}</td><td class="mono">{{ t.host }}</td><td class="mono">{{ t.ports.join(', ') }}</td>
            <td>{{ kinds[t.scope] }}</td><td><app-status [value]="t.isVerified ? 'Verified' : 'NotVerified'" /></td>
            <td>@if (auth.isOperator() && t.id !== null) {
              @if (t.proof) { <button mat-button type="button" (click)="proofId.set(t.id)">{{ t.isVerified ? 'Renew proof' : 'Prove ownership' }}</button> }
              <button mat-button type="button" (click)="remove(t)">Delete</button> }</td></tr>
        } @empty { <tr><td colspan="6" class="empty">No targets yet.</td></tr> }</tbody>
      </table></div>

      @if (proving(); as t) {
        <div class="proof stack">
          <div><h2>Prove that {{ t.host }} is yours</h2>
            <p class="muted">Only the owner can publish something on a domain. Do one of these two, then check. The proof is valid for 90 days.</p></div>
          <div class="grid">
            <div class="w6 stack way"><strong>With DNS</strong><p>Add a TXT record where you manage the domain:</p>
              <dl class="facts"><dt>Name</dt><dd><code>{{ t.proof!.dnsName }}</code></dd><dt>Value</dt><dd><code>{{ t.proof!.dnsValue }}</code></dd></dl>
              <div><button mat-flat-button type="button" [disabled]="actions.busy()" (click)="verify(t, 'DnsRecord')">Check DNS</button></div></div>
            <div class="w6 stack way"><strong>With a file</strong><p>Put a text file on the web server:</p>
              <dl class="facts"><dt>Address</dt><dd><code>{{ t.proof!.fileUrl }}</code></dd><dt>Content</dt><dd><code>{{ t.proof!.fileContent }}</code></dd></dl>
              <div><button mat-flat-button type="button" [disabled]="actions.busy()" (click)="verify(t, 'WebFile')">Check file</button></div></div>
          </div>
          <p class="muted">Without proof, only harmless tests are possible: they do what every visitor of the site does.</p>
          <div><button mat-button type="button" (click)="proofId.set(null)">Close</button></div>
        </div>
      }

      @if (auth.isOperator()) {
        <form class="stack" (ngSubmit)="add()">
          <h2>Add a target</h2>
          <div class="row">
            <mat-form-field class="compact"><mat-label>Name</mat-label><input matInput name="name" required maxlength="100" [(ngModel)]="name"></mat-form-field>
            <mat-form-field class="compact wide"><mat-label>Domain or IP address</mat-label><input matInput name="host" required placeholder="www.example.com" [(ngModel)]="host"></mat-form-field>
            <mat-form-field class="compact"><mat-label>Ports</mat-label><input matInput name="ports" placeholder="22, 80, 443" [(ngModel)]="ports"></mat-form-field>
            <mat-form-field class="compact wide"><mat-label>Web address (optional)</mat-label><input matInput name="httpUrl" placeholder="https://www.example.com/" [(ngModel)]="httpUrl"></mat-form-field>
          </div>
          @if (auth.isAdmin()) {
            <mat-checkbox name="permission" [(ngModel)]="hasPermission">I own this server or may test it. Needed for addresses in the local network.</mat-checkbox>
          } @else { <p class="muted">Addresses in the local network can only be added by an administrator.</p> }
          <div><button mat-flat-button type="submit" [disabled]="!name().trim() || !host().trim() || actions.busy()">Add target</button></div>
        </form>
      }
    </section>

    <section class="card">
      <header><h2>History</h2></header>
      <app-query-state [query]="history" />
      <div class="table-wrap"><table class="data">
        <thead><tr><th>Time</th><th>Test</th><th>Target</th><th>Status</th><th>Result</th><th>Started by</th><th></th></tr></thead>
        <tbody>@for (t of history.data()?.items; track t.id) {
          <tr [class.selected]="t.id === selectedId()"><td>{{ t.createdUtc | as: 'time' }}</td><td>{{ t.type | as: 'words' }}</td><td>{{ t.targetName }}</td>
            <td><app-status [value]="t.status" /></td><td class="wrap">{{ t.summary }}</td><td>{{ t.requestedBy }}</td>
            <td><button mat-button type="button" (click)="selectedId.set(t.id)">Details</button></td></tr>
        } @empty { <tr><td colspan="7" class="empty">No tests yet.</td></tr> }</tbody>
      </table></div>
      <mat-paginator [length]="history.data()?.totalCount ?? 0" [pageIndex]="page() - 1" [pageSize]="10" hidePageSize
                     (page)="page.set($event.pageIndex + 1)" aria-label="Pages of tests" />
    </section>`,
  styles: `
    .summary { font-size: 17px; font-weight: 500; margin: 4px 0; }
    .log { max-height: 420px; overflow-y: auto; margin-top: 12px; }
    .log td { vertical-align: top; }
    .about { font-size: 13px; margin-top: 4px; }
    mat-form-field.wide { width: 240px; }
    .proof { padding: 16px; border-radius: 3px; background: var(--inset); }
    .way { padding: 14px; border: 1px solid var(--line); border-radius: 3px; align-content: start; }`,
})
export class SecurityPage {
  protected readonly auth = inject(Auth);
  protected readonly actions = inject(Actions);
  private readonly changed = inject(Realtime).on('securityTest');
  protected readonly explanations = explanations;
  protected readonly kinds = { BuiltIn: 'Server settings', Private: 'Local network', Public: 'Internet' };
  protected readonly page = signal(1);
  protected readonly selectedId = signal<number | null>(null);

  protected readonly targets = liveQuery<TestTarget[]>(() => ({ url: '/api/v1/security/targets' }), { everyMs: 0 });
  protected readonly history = liveQuery<Paged<SecurityTest>>(
    () => ({ url: '/api/v1/security/scans', params: { page: this.page(), pageSize: 10 } }), { on: this.changed });
  protected readonly test = liveQuery<SecurityTest>(
    () => this.selectedId() === null ? null : { url: `/api/v1/security/scans/${this.selectedId()}` }, { everyMs: 5000, on: this.changed });

  /** Keeps your choice when the list is loaded again. */
  protected readonly targetName = linkedSignal<TestTarget[] | undefined, string>({
    source: this.targets.data,
    computation: (all, before) => all?.find((t) => t.name === before?.value)?.name ?? all?.[0]?.name ?? '',
  });
  protected readonly target = computed(() => this.targets.data()?.find((t) => t.name === this.targetName()));
  protected readonly type = linkedSignal<TestTarget | undefined, string>({
    source: this.target,
    computation: (target, before) => target?.availableTests.find((t) => t === before?.value) ?? target?.availableTests[0] ?? '',
  });
  protected readonly isBusy = computed(() => ['Queued', 'Running'].includes(this.test.data()?.status ?? ''));

  protected readonly proofId = signal<number | null>(null);
  protected readonly proving = computed(() => this.targets.data()?.find((t) => t.id !== null && t.id === this.proofId() && t.proof));
  protected readonly name = signal('');
  protected readonly host = signal('');
  protected readonly ports = signal('');
  protected readonly httpUrl = signal('');
  protected readonly hasPermission = signal(false);

  protected async start() {
    const test = await this.actions.send<SecurityTest>('POST', '/api/v1/security/scans', { targetName: this.targetName(), type: this.type() });
    if (test) this.selectedId.set(test.id);
    this.history.refresh();
  }

  protected async cancel(test: SecurityTest) {
    await this.actions.send('POST', `/api/v1/security/scans/${test.id}/cancel`, null);
    this.test.refresh();
  }

  protected async add() {
    const ports = this.ports().split(/[\s,;]+/).filter(Boolean).map(Number);
    if (ports.some((port) => !Number.isInteger(port) || port < 1 || port > 65535)) {
      this.actions.show('Enter ports as numbers from 1 to 65535, separated by commas.');
      return;
    }
    const target = await this.actions.send<TestTarget>('POST', '/api/v1/security/targets', {
      name: this.name().trim(), host: this.host().trim(), ports, httpUrl: this.httpUrl().trim() || null, downloadUrl: null,
      hasPermission: this.hasPermission(),
    }, 'Target added.');
    if (!target) return;
    for (const field of [this.name, this.host, this.ports, this.httpUrl]) field.set('');
    this.hasPermission.set(false);
    if (!target.isVerified) this.proofId.set(target.id);
    this.targets.refresh();
  }

  protected async verify(target: TestTarget, method: 'DnsRecord' | 'WebFile') {
    if (await this.actions.send('POST', `/api/v1/security/targets/${target.id}/verify`, { method }, `${target.host} is verified. All tests are available.`))
      this.proofId.set(null);
    this.targets.refresh();
  }

  protected async remove(target: TestTarget) {
    if (!confirm(`Delete the target ${target.name}? Its test results stay in the history.`)) return;
    await this.actions.send('DELETE', `/api/v1/security/targets/${target.id}`, null, 'Target deleted.');
    this.targets.refresh();
  }
}
