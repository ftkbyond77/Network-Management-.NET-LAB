import { Component, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { accounts, findScripts, inspectUrl, joinedQuery, runQuery } from './tools';

@Component({
  selector: 'app-attack-lab',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSlideToggleModule],
  template: `
    <section class="card stack">
      <header><h2 class="grow">SQL injection: the input becomes part of the command</h2>
        <mat-slide-toggle [(ngModel)]="useParameters">Use parameters</mat-slide-toggle></header>
      <div class="row">
        <mat-form-field class="compact wide"><mat-label>User name</mat-label><input matInput autocomplete="off" [(ngModel)]="user"></mat-form-field>
        <mat-form-field class="compact wide"><mat-label>Password</mat-label><input matInput autocomplete="off" [(ngModel)]="password"></mat-form-field>
        <span class="muted">Try:</span>
        <button mat-stroked-button type="button" (click)="fill('alice', 'sunflower')">Honest user</button>
        <button mat-stroked-button type="button" (click)="fill(comment, '')">Admin without password</button>
        <button mat-stroked-button type="button" (click)="fill('x', always)">Everybody</button>
      </div>
      <div><strong>What the database receives</strong><pre class="term" tabindex="0">{{ query() }}</pre></div>
      <p class="notice" [class.good]="result().kind === 'good'" [class.bad]="result().kind === 'bad'" role="status">{{ result().text }}</p>
      @if (result().rows.length) {
        <div class="table-wrap"><table class="data"><thead><tr><th>Name</th><th>Role</th></tr></thead><tbody>@for (r of result().rows; track r.name) { <tr><td>{{ r.name }}</td><td>{{ r.role }}</td></tr> }</tbody></table></div>
      }
      <p class="learn">@if (useParameters()) { Command and values travel separately. Whatever the visitor types stays a value, so nothing has to be filtered. This platform sends all its queries this way. }
        @else { The program glues the input into the command. A quote ends the text early, and the rest is read as a command. Switch on "Use parameters" to see the solution. }</p>
    </section>

    <section class="card stack">
      <header><h2 class="grow">Cross-site scripting: the input becomes part of the page</h2>
        <mat-slide-toggle [(ngModel)]="escape">Escape output</mat-slide-toggle></header>
      <mat-form-field class="field"><mat-label>Comment of a visitor</mat-label><textarea matInput rows="2" [(ngModel)]="comment2"></textarea></mat-form-field>
      <div><strong>What every other visitor receives</strong><pre class="term" tabindex="0">{{ page() }}</pre></div>
      @if (scripts().length) {
        <div class="notice bad" role="status"><div><strong>The browser of every visitor would run this:</strong>@for (s of scripts(); track $index) { <p class="mono">{{ s }}</p> }</div></div>
      } @else { <p class="notice good" role="status">{{ escape() ? 'Shown as plain text. Nothing runs.' : 'This comment contains no code.' }}</p> }
      <p class="learn">The code runs with the rights of the visitor: it can read the page and act in their name. Protection has layers: escape output (Angular does it by itself), a Content Security Policy that forbids foreign scripts, and cookies that scripts cannot read. This platform uses all three.</p>
    </section>

    <section class="card stack">
      <header><h2>Phishing: who owns this address?</h2></header>
      <mat-form-field class="field"><mat-label>Address from an e-mail</mat-label><input matInput autocomplete="off" [(ngModel)]="url"></mat-form-field>
      <div class="row"><span class="muted">Try:</span>@for (e of examples; track e) { <button mat-stroked-button type="button" (click)="url.set(e)">{{ e }}</button> }</div>
      @if (report(); as r) {
        <p class="url mono"><span class="muted">{{ r.before }}</span><strong>{{ r.domain }}</strong><span class="muted">{{ r.after }}</span></p>
        <p>Only the marked part counts. Whoever registered <strong>{{ r.domain }}</strong> decides about everything else in the address.</p>
        <ul class="checks">@for (c of r.checks; track c.title) {
          <li><span class="material-icons-outlined" [class.ok]="c.ok" [class.no]="!c.ok" [attr.aria-label]="c.ok ? 'Good' : 'Suspicious'">{{ c.ok ? 'check_circle' : 'warning' }}</span><div><strong>{{ c.title }}</strong><p class="muted">{{ c.text }}</p></div></li> }</ul>
      } @else { <p class="notice">Enter a web address.</p> }
      <p class="learn">Read an address from the first single slash to the left: the last two or three words before it are the owner. No program can decide this for you with certainty. When in doubt, do not click. Open the site from your own bookmark.</p>
    </section>`,
  styles: `
    :host { display: grid; gap: 28px; } mat-form-field.wide { width: 240px; } pre { margin: 8px 0 0; }
    .url { padding: 14px; border-radius: 3px; background: var(--inset); overflow-wrap: anywhere; font-size: 16px; }
    .url strong { padding: 2px 4px; border-radius: 3px; background: var(--warn-soft); color: var(--warn); }
    .checks { display: grid; gap: 12px; margin: 0; padding: 0; list-style: none; grid-template-columns: repeat(auto-fit, minmax(300px, 1fr)); }
    .checks li { display: flex; gap: 10px; } .ok { color: var(--good); } .no { color: var(--warn); }
    @media (max-width: 400px) { .checks { grid-template-columns: minmax(0, 1fr); } }`,
})
export class AttackLab {
  protected readonly comment = "admin' --";
  protected readonly always = "' OR '1'='1";
  protected readonly user = signal(this.comment);
  protected readonly password = signal('');
  protected readonly useParameters = signal(false);
  protected readonly query = computed(() => this.useParameters()
    ? `SELECT * FROM users WHERE name = @name AND password = @password\n\n@name     = ${JSON.stringify(this.user())}\n@password = ${JSON.stringify(this.password())}`
    : joinedQuery(this.user(), this.password()));

  protected readonly result = computed(() => {
    const honest = accounts.filter((a) => a.name === this.user() && a.password === this.password());
    const rows = this.useParameters() ? honest : runQuery(this.query());
    if (!rows) return { kind: 'bad', rows: [], text: 'The database reports a syntax error. For an attacker this is good news: the input reaches the command.' };
    if (!rows.length) return { kind: '', rows, text: 'No row found. Sign-in refused.' };
    return honest.length === rows.length
      ? { kind: 'good', rows, text: 'Right name and password. Sign-in accepted.' }
      : { kind: 'bad', rows, text: `Broken in: ${rows.length === 1 ? `signed in as ${rows[0].name}` : `${rows.length} accounts returned`} without the right password.` };
  });

  protected readonly comment2 = signal('Nice shop! <img src=x onerror="sendToAttacker(document.cookie)">');
  protected readonly escape = signal(false);
  protected readonly page = computed(() => `<p class="comment">${this.escape() ? escapeHtml(this.comment2()) : this.comment2()}</p>`);
  protected readonly scripts = computed(() => findScripts(this.page()));

  protected readonly url = signal('https://www.my-bank.com.secure-login.example/verify');
  protected readonly examples = ['https://my-bank.com@198.51.100.7/', 'http://xn--pple-43d.com/', 'https://www.example.co.th/help'];
  protected readonly report = computed(() => inspectUrl(this.url()));

  protected fill(user: string, password: string) {
    this.user.set(user);
    this.password.set(password);
  }
}

const escapeHtml = (text: string) =>
  text.replace(/[&<>"']/g, (sign) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[sign]!);
