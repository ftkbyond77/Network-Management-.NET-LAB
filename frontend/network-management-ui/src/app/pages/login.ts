import { Component, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router } from '@angular/router';
import { Auth } from '../core/auth';
import { errorText } from '../core/live-query';

@Component({
  imports: [FormsModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <main>
      <form class="card" (ngSubmit)="login()">
        <img src="favicon.svg" alt="" width="32" height="32">
        <h1>Sign in to Network Management</h1>
        @if (error()) { <p class="notice bad" role="alert">{{ error() }}</p> }
        <mat-form-field class="field"><mat-label>User name</mat-label>
          <input matInput name="userName" autocomplete="username" required [(ngModel)]="userName"></mat-form-field>
        <mat-form-field class="field"><mat-label>Password</mat-label>
          <input matInput name="password" type="password" autocomplete="current-password" required [(ngModel)]="password"></mat-form-field>
        @if (needsCode()) {
          <mat-form-field class="field"><mat-label>Code from your authenticator app</mat-label>
            <input matInput name="code" autocomplete="one-time-code" maxlength="40" required [(ngModel)]="code">
            <mat-hint>Phone lost? Enter one of your recovery codes.</mat-hint></mat-form-field>
        }
        <button mat-flat-button type="submit" [disabled]="busy() || !userName() || !password() || (needsCode() && !code())">Sign in</button>
        @if (isEncrypted) { <p class="muted lock"><span class="material-icons-outlined" aria-hidden="true">lock</span>This connection is encrypted.</p> }
      </form>
    </main>`,
  styles: `
    main { min-height: 100dvh; display: grid; place-items: center; padding: 16px; }
    form { display: grid; gap: 14px; width: min(380px, 100%); padding: 28px 0; }
    h1 { margin-bottom: 8px; }
    .lock { display: flex; align-items: center; gap: 6px; font-size: 13px; }
    .lock span { font-size: 16px; }`,
})
export class LoginPage {
  readonly returnUrl = input<string>();
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);
  protected readonly userName = signal('');
  protected readonly password = signal('');
  protected readonly code = signal('');
  protected readonly needsCode = signal(false);
  protected readonly isEncrypted = location.protocol === 'https:';
  protected readonly error = signal('');
  protected readonly busy = signal(false);

  protected login() {
    this.busy.set(true);
    this.error.set('');
    this.auth.login(this.userName(), this.password(), this.code().trim()).subscribe({
      // navigateByUrl stays inside this app, so a crafted returnUrl cannot lead to another site.
      next: () => void this.router.navigateByUrl(this.returnUrl() || '/overview'),
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        // The password was right. Keep it and ask for the second factor.
        if (error.error?.needsCode) {
          this.needsCode.set(true);
          return;
        }
        this.error.set(errorText(error));
        this.code.set('');
        if (!this.needsCode()) this.password.set('');
      },
    });
  }
}
