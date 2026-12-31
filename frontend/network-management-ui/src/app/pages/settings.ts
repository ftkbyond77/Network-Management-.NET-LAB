import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { Router } from '@angular/router';
import qrcode from 'qrcode-generator';
import { Actions } from '../core/actions';
import { Auth } from '../core/auth';
import { liveQuery } from '../core/live-query';
import { AuditEntry, Paged, Role, TwoFactorSetup, TwoFactorStatus, User } from '../core/models';
import { FormatPipe } from '../shared/format';
import { PageHeader, QueryState, Status } from '../shared/ui';

@Component({
  imports: [PageHeader, QueryState, Status, FormatPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatPaginatorModule],
  template: `
    <app-page-header title="Settings" text="Your account, users and the audit log" />

    <section class="card">
      <header><h2>Change your password</h2><span class="muted">At least 12 characters. You sign in again afterwards.</span></header>
      <form class="row" (ngSubmit)="changePassword()">
        <mat-form-field class="compact wide"><mat-label>Current password</mat-label><input matInput type="password" name="current" autocomplete="current-password" required [(ngModel)]="current"></mat-form-field>
        <mat-form-field class="compact wide"><mat-label>New password</mat-label><input matInput type="password" name="next" autocomplete="new-password" required minlength="12" [(ngModel)]="next"></mat-form-field>
        <button mat-flat-button type="submit" [disabled]="!current() || next().length < 12 || actions.busy()">Change password</button>
      </form>
    </section>

    <section class="card stack">
      <header><h2>Two-factor sign-in</h2>
        @if (twoFactor.data(); as t) { <app-status [value]="t.isEnabled ? 'On' : 'Off'" /> }</header>
      <app-query-state [query]="twoFactor" />
      @if (recoveryCodes().length) {
        <div class="notice"><strong>Save these recovery codes now. They are shown only once, and each works once if you lose your phone.</strong></div>
        <div class="codes mono">@for (c of recoveryCodes(); track c) { <span>{{ c }}</span> }</div>
        <div><button mat-flat-button type="button" (click)="recoveryCodes.set([])">I have saved them</button></div>
      } @else if (twoFactor.data()?.isEnabled) {
        <p class="muted">Signing in needs your password and a code from your phone. {{ twoFactor.data()?.recoveryCodesLeft }} recovery codes are left.</p>
        <form class="row" (ngSubmit)="disableTwoFactor()">
          <mat-form-field class="compact wide"><mat-label>Your password</mat-label><input matInput type="password" name="confirm" autocomplete="current-password" required [(ngModel)]="confirmPassword"></mat-form-field>
          <button mat-stroked-button type="submit" [disabled]="!confirmPassword() || actions.busy()">Turn off</button>
        </form>
      } @else if (setup(); as s) {
        <div class="setup">
          <img [src]="qrCode()" width="190" height="190" alt="QR code for the authenticator app">
          <div class="stack">
            <p>1. Scan the code with an authenticator app, for example Google Authenticator, Microsoft Authenticator or Aegis. Without a camera, type this key: <code>{{ s.secret }}</code></p>
            <p>2. Enter the six digits that the app shows.</p>
            <form class="row" (ngSubmit)="enableTwoFactor()">
              <mat-form-field class="compact"><mat-label>Code</mat-label><input matInput name="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" required [(ngModel)]="code"></mat-form-field>
              <button mat-flat-button type="submit" [disabled]="code().trim().length !== 6 || actions.busy()">Turn on</button>
            </form>
          </div>
        </div>
      } @else {
        <p class="muted">A stolen password is then not enough: signing in also needs a code from your phone.</p>
        <div><button mat-flat-button type="button" [disabled]="actions.busy()" (click)="setUpTwoFactor()">Set up two-factor sign-in</button></div>
      }
    </section>

    @if (auth.isAdmin()) {
      <section class="card stack">
        <header><h2>Users</h2><span class="muted">Viewers read. Operators also run captures and tests. Admins also manage users.</span></header>
        <app-query-state [query]="users" />
        <div class="table-wrap"><table class="data">
          <thead><tr><th>Name</th><th>Role</th><th>Two-factor</th><th>Access</th></tr></thead>
          <tbody>@for (u of users.data(); track u.id) {
            <tr><td>{{ u.userName }}</td>
              <td><mat-form-field class="compact"><mat-select [ngModel]="u.role" (ngModelChange)="update(u, $event, u.isEnabled)" [attr.aria-label]="'Role of ' + u.userName">
                @for (r of roles; track r) { <mat-option [value]="r">{{ r }}</mat-option> }</mat-select></mat-form-field></td>
              <td>@if (u.twoFactorEnabled) { <button mat-stroked-button type="button" (click)="resetTwoFactor(u)">Reset</button> } @else { Off }</td>
              <td><button mat-stroked-button type="button" (click)="update(u, u.role, !u.isEnabled)">{{ u.isEnabled ? 'Turn off access' : 'Turn on access' }}</button></td></tr>
          }</tbody>
        </table></div>
        <form class="row" (ngSubmit)="create()">
          <mat-form-field class="compact"><mat-label>New user name</mat-label><input matInput name="userName" autocomplete="off" required [(ngModel)]="userName"></mat-form-field>
          <mat-form-field class="compact wide"><mat-label>Password</mat-label><input matInput type="password" name="password" autocomplete="new-password" required [(ngModel)]="password"></mat-form-field>
          <mat-form-field class="compact"><mat-label>Role</mat-label><mat-select name="role" [(ngModel)]="role">@for (r of roles; track r) { <mat-option [value]="r">{{ r }}</mat-option> }</mat-select></mat-form-field>
          <button mat-flat-button type="submit" [disabled]="!userName() || password().length < 12 || actions.busy()">Add user</button>
        </form>
      </section>

      <section class="card">
        <header><h2>Audit log</h2><span class="muted">Who did what, and when</span></header>
        <app-query-state [query]="audit" />
        <div class="table-wrap"><table class="data">
          <thead><tr><th>Time</th><th>User</th><th>Action</th><th>Detail</th><th>From</th><th>Result</th></tr></thead>
          <tbody>@for (a of audit.data()?.items; track $index) {
            <tr><td>{{ a.timeUtc | as: 'time' }}</td><td>{{ a.userName }}</td><td>{{ a.action | as: 'words' }}</td><td class="wrap">{{ a.detail }}</td><td class="mono">{{ a.ipAddress }}</td>
              <td><app-status [value]="a.success ? 'Success' : 'Failed'" /></td></tr>
          }</tbody>
        </table></div>
        <mat-paginator [length]="audit.data()?.totalCount ?? 0" [pageIndex]="page() - 1" [pageSize]="15" hidePageSize
                       (page)="page.set($event.pageIndex + 1)" aria-label="Pages of the audit log" />
      </section>
    }`,
  styles: `mat-form-field.wide { width: 240px; }
    .setup { display: flex; gap: 24px; flex-wrap: wrap; align-items: center; }
    .setup > div { flex: 1; min-width: 260px; }
    .setup img { border-radius: 3px; background: #fff; image-rendering: pixelated; }
    .codes { display: grid; grid-template-columns: repeat(auto-fill, minmax(170px, 1fr)); gap: 8px; }`,
})
export class SettingsPage {
  protected readonly auth = inject(Auth);
  protected readonly actions = inject(Actions);
  private readonly router = inject(Router);
  protected readonly roles: Role[] = ['Viewer', 'Operator', 'Admin'];
  protected readonly current = signal('');
  protected readonly next = signal('');
  protected readonly userName = signal('');
  protected readonly password = signal('');
  protected readonly role = signal<Role>('Viewer');
  protected readonly page = signal(1);

  protected readonly twoFactor = liveQuery<TwoFactorStatus>(() => ({ url: '/api/v1/auth/two-factor' }), { everyMs: 0 });
  protected readonly setup = signal<TwoFactorSetup | null>(null);
  protected readonly recoveryCodes = signal<string[]>([]);
  protected readonly code = signal('');
  protected readonly confirmPassword = signal('');
  /** Drawn in the browser. The secret must not go to an online QR service. */
  protected readonly qrCode = computed(() => {
    const setup = this.setup();
    if (!setup) return '';
    const code = qrcode(0, 'M');
    code.addData(setup.uri);
    code.make();
    return code.createDataURL(6, 12);
  });

  protected readonly users = liveQuery<User[]>(() => this.auth.isAdmin() ? { url: '/api/v1/users' } : null, { everyMs: 0 });
  protected readonly audit = liveQuery<Paged<AuditEntry>>(
    () => this.auth.isAdmin() ? { url: '/api/v1/system/audit', params: { page: this.page(), pageSize: 15 } } : null);

  protected async changePassword() {
    const done = await this.actions.send('POST', '/api/v1/auth/password',
      { currentPassword: this.current(), newPassword: this.next() }, 'Password changed. Sign in with the new one.');
    if (!done) return;
    this.auth.session.set(null);
    void this.router.navigate(['/login']);
  }

  protected async setUpTwoFactor() {
    this.setup.set(await this.actions.send<TwoFactorSetup>('POST', '/api/v1/auth/two-factor/setup', null) ?? null);
  }

  protected async enableTwoFactor() {
    const codes = await this.actions.send<string[]>('POST', '/api/v1/auth/two-factor/enable', { code: this.code().trim() });
    this.code.set('');
    if (!codes) return;
    this.recoveryCodes.set(codes);
    this.setup.set(null);
    this.twoFactor.refresh();
  }

  protected async disableTwoFactor() {
    const done = await this.actions.send('POST', '/api/v1/auth/two-factor/disable', { password: this.confirmPassword() },
      'Two-factor sign-in is off. Sign in again.');
    this.confirmPassword.set('');
    if (!done) return;
    this.auth.session.set(null);
    void this.router.navigate(['/login']);
  }

  protected async resetTwoFactor(user: User) {
    if (!confirm(`Turn off two-factor sign-in for ${user.userName}? Do this only when you are sure who asks for it.`)) return;
    await this.actions.send('POST', `/api/v1/users/${user.id}/reset-two-factor`, null, `${user.userName} can sign in with the password only.`);
    this.users.refresh();
  }

  protected async create() {
    const user = await this.actions.send('POST', '/api/v1/users',
      { userName: this.userName(), password: this.password(), role: this.role() }, 'User added.');
    if (!user) return;
    this.userName.set('');
    this.password.set('');
    this.users.refresh();
  }

  protected async update(user: User, role: Role, isEnabled: boolean) {
    await this.actions.send('PUT', `/api/v1/users/${user.id}`, { role, isEnabled }, `${user.userName} updated.`);
    // Also after a refusal, so the list shows what is really stored.
    this.users.data()?.length && this.users.refresh();
  }
}
