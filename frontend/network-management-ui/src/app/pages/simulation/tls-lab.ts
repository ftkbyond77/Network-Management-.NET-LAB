import { Component, computed, linkedSignal, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { toHex } from './tools';

interface Step { from: 'client' | 'server'; name: string; says: string; seen: string; secret: boolean; }

@Component({
  selector: 'app-tls-lab',
  imports: [FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  template: `
    <section class="card stack">
      <header><h2 class="grow">The handshake, message by message</h2>
        <mat-form-field class="compact wide"><mat-label>Website</mat-label><input matInput [(ngModel)]="site"></mat-form-field>
        <mat-button-toggle-group [(ngModel)]="version" aria-label="TLS version" hideSingleSelectionIndicator>
          <mat-button-toggle value="1.3">TLS 1.3</mat-button-toggle><mat-button-toggle value="1.2">TLS 1.2</mat-button-toggle></mat-button-toggle-group></header>

      <div class="ends"><strong>Your browser</strong><strong>{{ host() }}</strong></div>
      <ol class="steps">
        @for (s of steps().slice(0, shown()); track $index) {
          <li [class.back]="s.from === 'server'"><div class="message">
            <p><strong>{{ s.name }}</strong> <span class="badge" [class.good]="s.secret" [class.warn]="!s.secret">
              <span class="material-icons-outlined" aria-hidden="true">{{ s.secret ? 'lock' : 'visibility' }}</span>{{ s.secret ? 'encrypted' : 'readable' }}</span></p>
            <p>{{ s.says }}</p><p class="muted">A listener sees: {{ s.seen }}</p></div></li>
        }
      </ol>
      <div class="row">
        <button mat-flat-button type="button" [disabled]="shown() >= steps().length" (click)="next()">Next message</button>
        <button mat-button type="button" (click)="shown.set(steps().length)">Show all</button>
        <button mat-button type="button" (click)="shown.set(1)">Start again</button>
        <span class="muted">{{ shown() }} of {{ steps().length }}</span>
      </div>
      <p class="learn">TLS 1.3 needs one round trip before the first data, TLS 1.2 needs two. In both, the name of the website is readable in the first message, so your internet provider still learns which site you visit, but not what you do there.</p>
    </section>

    <section class="card stack">
      <header><h2>How two strangers agree on a secret</h2></header>
      <p class="muted">A real key exchange (ECDH, curve P-256) between two parties inside this tab.</p>
      <div><button mat-flat-button type="button" (click)="exchange()">Create new keys</button></div>
      @if (keys(); as k) {
        <div class="grid">
          <div class="w4 stack party"><strong>Browser calculates</strong><p class="muted">own private key × public key of the server</p><code>{{ k.browser }}</code></div>
          <div class="w4 stack party"><strong>Listener has</strong><p class="muted">both public keys, and that is not enough</p><code>{{ k.publicA }}</code><code>{{ k.publicB }}</code></div>
          <div class="w4 stack party"><strong>Server calculates</strong><p class="muted">own private key × public key of the browser</p><code>{{ k.server }}</code></div>
        </div>
        <p role="status"><strong>{{ k.browser === k.server ? 'Both sides have the same secret, and it was never sent.' : 'The secrets differ.' }}</strong></p>
      }
      <p class="learn">The keys are thrown away after the connection. Whoever records the traffic today and steals the key of the server next year can still not read it. This is called forward secrecy.</p>
    </section>

    <section class="card stack">
      <header><h2 class="grow">What the person next to you in the café sees</h2>
        <mat-button-toggle-group [(ngModel)]="scheme" aria-label="Protocol" hideSingleSelectionIndicator>
          <mat-button-toggle value="http">http</mat-button-toggle><mat-button-toggle value="https">https</mat-button-toggle></mat-button-toggle-group></header>
      <div class="row">
        <mat-form-field class="compact"><mat-label>User name</mat-label><input matInput autocomplete="off" [(ngModel)]="user"></mat-form-field>
        <mat-form-field class="compact"><mat-label>Example password</mat-label><input matInput autocomplete="off" [(ngModel)]="password"></mat-form-field>
      </div>
      <pre class="term" aria-label="Captured data">{{ captured() }}</pre>
      <p class="learn">@if (scheme() === 'http') { Everything is readable, and it can also be changed on the way: a wrong account number, an added script. No special skill is needed, only a program such as Wireshark on the same network. }
        @else { Only address, name of the site, size and time are visible. The bytes shown here are random, as encrypted data looks to a stranger. }</p>
    </section>

    <section class="card stack">
      <header><h2 class="grow">When the certificate is wrong</h2>
        <mat-form-field class="compact wide"><mat-label>Certificate</mat-label><mat-select [(ngModel)]="problem">
          @for (p of problems; track p.id) { <mat-option [value]="p.id">{{ p.label }}</mat-option> }</mat-select></mat-form-field></header>
      <div class="browser"><div class="address"><span class="material-icons-outlined" aria-hidden="true">{{ chosen().code ? 'warning' : 'lock' }}</span>https://{{ host() }}</div>
        <div class="page">@if (chosen().code) { <h3>Your connection is not private</h3><p>Attackers might be trying to steal your information from {{ host() }}.</p><code>{{ chosen().code }}</code> }
          @else { <h3>Welcome to {{ host() }}</h3><p>The page loads normally.</p> }</div></div>
      <p class="learn">{{ chosen().text }}</p>
    </section>

    <section class="card stack">
      <header><h2>From SSL to TLS</h2></header>
      <div class="table-wrap"><table class="data"><thead><tr><th>Version</th><th>Year</th><th>Use it?</th><th>Why</th></tr></thead>
        <tbody>@for (v of history; track v[0]) { <tr><td>{{ v[0] }}</td><td>{{ v[1] }}</td><td><span class="badge" [class.good]="v[2] === 'Yes'" [class.bad]="v[2] === 'No'">{{ v[2] }}</span></td><td class="wrap">{{ v[3] }}</td></tr> }</tbody></table></div>
      <p class="learn">SSL is the old name. People still say "SSL certificate", but every current connection uses TLS. To check a real server, use the test "TLS certificate" on the page Security testing.</p>
    </section>`,
  styles: `
    :host { display: grid; gap: 28px; } mat-form-field.wide { width: 250px; }
    .ends { display: flex; justify-content: space-between; gap: 12px; overflow-wrap: anywhere; }
    .steps { display: grid; gap: 10px; margin: 0; padding: 12px 0; list-style: none; border-inline: 2px solid var(--line); }
    .steps li { display: flex; align-items: center; gap: 0; padding-right: 12%; }
    .steps li::before { content: ''; width: 18px; height: 2px; background: var(--blue); flex: none; }
    .steps li.back { flex-direction: row-reverse; padding: 0 0 0 12%; }
    .message { flex: 1; min-width: 0; padding: 10px 14px; border-radius: 3px; background: var(--inset); display: grid; gap: 4px; animation: appear .25s; overflow-wrap: anywhere; }
    @keyframes appear { from { opacity: 0; transform: translateY(6px); } }
    .party { padding: 14px; border: 1px solid var(--line); border-radius: 3px; align-content: start; }
    .browser { border: 1px solid var(--line); border-radius: 3px; overflow: hidden; }
    .address { display: flex; gap: 8px; align-items: center; padding: 8px 14px; background: var(--track); font-family: var(--mono); font-size: 13px; overflow-wrap: anywhere; }
    .address span { font-size: 17px; } .page { padding: 24px; display: grid; gap: 10px; justify-items: start; } h3 { font-size: 18px; }`,
})
export class TlsLab {
  protected readonly site = signal('www.example.com');
  protected readonly host = computed(() => this.site().trim().replace(/^[a-z]+:\/\//i, '').split('/')[0] || 'www.example.com');
  protected readonly version = signal<'1.2' | '1.3'>('1.3');
  protected readonly steps = computed(() => this.version() === '1.3' ? handshake13(this.host()) : handshake12(this.host()));
  protected readonly shown = linkedSignal({ source: this.version, computation: () => 1 });

  protected readonly keys = signal<{ publicA: string; publicB: string; browser: string; server: string } | null>(null);

  protected readonly scheme = signal<'http' | 'https'>('http');
  protected readonly user = signal('alice');
  protected readonly password = signal('sunshine');
  protected readonly captured = computed(() => {
    const body = new URLSearchParams({ user: this.user(), password: this.password() }).toString();
    if (this.scheme() === 'http')
      return `POST /login HTTP/1.1\nHost: ${this.host()}\nContent-Type: application/x-www-form-urlencoded\nContent-Length: ${body.length}\n\n${body}`;
    const bytes = toHex(crypto.getRandomValues(new Uint8Array(96 + body.length))).replace(/(..)/g, '$1 ').replace(/(.{48})/g, '$1\n');
    return `TLS Client Hello, server name: ${this.host()}\nTLS Application Data:\n${bytes}`;
  });

  protected readonly problem = signal('none');
  protected readonly problems = [
    { id: 'none', label: 'Everything is right', code: '', text: 'The browser checks four things: the name matches, the dates are valid, a trusted authority signed the certificate, and the server owns the matching private key.' },
    { id: 'expired', label: 'Expired', code: 'NET::ERR_CERT_DATE_INVALID', text: 'Usually somebody forgot to renew it. Certificates end on purpose, so that stolen ones do not work forever. Renewal should be automatic.' },
    { id: 'name', label: 'For another name', code: 'NET::ERR_CERT_COMMON_NAME_INVALID', text: 'The certificate is real, but belongs to another site. Either a wrong setting on the server, or somebody redirected you.' },
    { id: 'self', label: 'Signed by itself', code: 'NET::ERR_CERT_AUTHORITY_INVALID', text: 'The connection is encrypted, but nobody confirms with whom. This is normal for a private server that you set up yourself, such as this platform on your computer, and a reason to leave on any public site.' },
    { id: 'revoked', label: 'Revoked', code: 'NET::ERR_CERT_REVOKED', text: 'The authority withdrew the certificate before its end, for example because the private key was stolen.' },
  ];
  protected readonly chosen = computed(() => this.problems.find((p) => p.id === this.problem())!);

  protected readonly history = [
    ['SSL 2.0', '1995', 'No', 'An attacker could force weak encryption. Forbidden since 2011.'],
    ['SSL 3.0', '1996', 'No', 'Broken by the POODLE attack in 2014.'],
    ['TLS 1.0', '1999', 'No', 'Old methods, BEAST attack. Browsers removed it in 2020.'],
    ['TLS 1.1', '2006', 'No', 'Little better than 1.0. Removed together with it.'],
    ['TLS 1.2', '2008', 'Yes', 'Safe with modern ciphers (ECDHE with AES-GCM or ChaCha20).'],
    ['TLS 1.3', '2018', 'Yes', 'Faster, all weak choices removed, and the certificate is hidden from listeners.'],
  ];

  protected next() {
    this.shown.update((n) => n + 1);
  }

  protected async exchange() {
    const algorithm = { name: 'ECDH', namedCurve: 'P-256' };
    const [a, b] = await Promise.all([0, 1].map(() => crypto.subtle.generateKey(algorithm, false, ['deriveBits']) as Promise<CryptoKeyPair>));
    const secret = async (own: CryptoKeyPair, other: CryptoKeyPair) =>
      toHex(new Uint8Array(await crypto.subtle.deriveBits({ name: 'ECDH', public: other.publicKey }, own.privateKey, 256)));
    const raw = async (pair: CryptoKeyPair) => toHex(new Uint8Array(await crypto.subtle.exportKey('raw', pair.publicKey)));
    this.keys.set({ publicA: await raw(a), publicB: await raw(b), browser: await secret(a, b), server: await secret(b, a) });
  }
}

const data = (host: string): Step[] => [
  { from: 'client', name: 'Application data', says: `GET / from ${host}, with cookies and form fields.`, seen: 'random bytes, their size and the time.', secret: true },
  { from: 'server', name: 'Application data', says: 'The page.', seen: 'random bytes, their size and the time.', secret: true },
];

const handshake13 = (host: string): Step[] => [
  { from: 'client', name: 'Client Hello', says: `I want ${host}. I can do TLS 1.3 with these ciphers, and here is my public key for the exchange.`, seen: `the name ${host} and the list of ciphers.`, secret: false },
  { from: 'server', name: 'Server Hello', says: 'We take TLS_AES_128_GCM_SHA256. Here is my public key. From now on both sides can calculate the same secret.', seen: 'the chosen cipher and the public key.', secret: false },
  { from: 'server', name: 'Certificate', says: `This is my certificate for ${host}, signed by an authority that your browser trusts.`, seen: 'random bytes.', secret: true },
  { from: 'server', name: 'Certificate Verify and Finished', says: 'This signature over our conversation proves that I own the private key of the certificate.', seen: 'random bytes.', secret: true },
  { from: 'client', name: 'Finished', says: 'Checked. Nobody changed our messages.', seen: 'random bytes.', secret: true },
  ...data(host),
];

const handshake12 = (host: string): Step[] => [
  { from: 'client', name: 'Client Hello', says: `I want ${host}. I can do TLS 1.2 with these ciphers.`, seen: `the name ${host} and the list of ciphers.`, secret: false },
  { from: 'server', name: 'Server Hello and Certificate', says: `We take ECDHE-RSA-AES128-GCM-SHA256. This is my certificate for ${host}.`, seen: 'the complete certificate.', secret: false },
  { from: 'server', name: 'Server Key Exchange', says: 'Here is my public key for this connection, signed with the key of the certificate.', seen: 'the public key.', secret: false },
  { from: 'client', name: 'Client Key Exchange', says: 'Here is my public key. Now both sides can calculate the same secret.', seen: 'the public key.', secret: false },
  { from: 'client', name: 'Change Cipher Spec and Finished', says: 'From now on I encrypt. Here is a check over everything so far.', seen: 'that encryption begins.', secret: true },
  { from: 'server', name: 'Change Cipher Spec and Finished', says: 'So do I, and the check is right.', seen: 'that encryption begins.', secret: true },
  ...data(host),
];
