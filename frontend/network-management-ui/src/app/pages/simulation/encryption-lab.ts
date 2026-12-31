import { Component, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { encode, toHex } from './tools';

type Bytes = Uint8Array<ArrayBuffer>;

@Component({
  selector: 'app-encryption-lab',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <section class="card stack">
      <header><h2>Encrypt a message (AES-256-GCM)</h2></header>
      <div class="grid">
        <mat-form-field class="field w6"><mat-label>Message</mat-label><input matInput [(ngModel)]="message"></mat-form-field>
        <mat-form-field class="field w6"><mat-label>Password</mat-label><input matInput autocomplete="off" [(ngModel)]="password"></mat-form-field>
      </div>
      <div><button mat-flat-button type="button" [disabled]="!password()" (click)="encrypt()">Encrypt</button></div>

      @if (box(); as b) {
        <ol class="flow">
          <li><strong>Password becomes a key</strong><p class="muted">PBKDF2, 210,000 rounds, with a random salt</p><code>{{ hex(b.salt) }}</code></li>
          <li><strong>A number used once</strong><p class="muted">So the same message never looks the same</p><code>{{ hex(b.nonce) }}</code></li>
          <li><strong>Encrypted message</strong><p class="muted">All that a stranger sees</p><code>{{ hex(b.data).slice(0, -32) }}</code></li>
          <li><strong>Seal</strong><p class="muted">Shows whether anybody changed something</p><code>{{ hex(b.data).slice(-32) }}</code></li>
        </ol>
        <div class="row">
          <mat-form-field class="compact wide"><mat-label>Password of the receiver</mat-label><input matInput autocomplete="off" [(ngModel)]="receiverPassword"></mat-form-field>
          <button mat-flat-button type="button" (click)="decrypt()">Decrypt</button>
          <button mat-stroked-button type="button" (click)="tamper()">Change one bit on the way</button>
        </div>
        @if (opened(); as o) { <p class="notice" [class.good]="o.ok" [class.bad]="!o.ok" role="status">{{ o.text }}</p> }
      }
      <p class="learn">Encrypt twice with the same password: the result differs every time. Change one bit: GCM refuses to decrypt instead of returning a wrong message. This platform protects its keys in the database the same way.</p>
    </section>

    <section class="card stack">
      <header><h2>Sign a message (ECDSA)</h2></header>
      <mat-form-field class="field"><mat-label>Contract</mat-label><input matInput [(ngModel)]="contract"></mat-form-field>
      <div class="row"><button mat-flat-button type="button" (click)="sign()">Sign with the private key</button>
        <button mat-stroked-button type="button" [disabled]="!signature()" (click)="verify()">Check with the public key</button></div>
      @if (signature(); as s) { <dl class="facts"><dt>Public key</dt><dd class="mono">{{ publicKey() }}</dd><dt>Signature</dt><dd class="mono">{{ hex(s) }}</dd></dl> }
      @if (verified(); as v) { <p class="notice" [class.good]="v.ok" [class.bad]="!v.ok" role="status">{{ v.text }}</p> }
      <p class="learn">Sign, change the contract, then check again. Encryption hides a message; a signature proves who wrote it and that nobody changed it. Everybody may know the public key. Websites, software updates and Git use this.</p>
    </section>

    <section class="card stack">
      <header><h2>Which tool for which job?</h2></header>
      <div class="table-wrap"><table class="data"><thead><tr><th></th><th>Way back?</th><th>Key</th><th>Question it answers</th><th>Today</th><th>Outdated</th></tr></thead>
        <tbody>@for (r of overview; track r[0]) { <tr>@for (cell of r; track $index) { <td>{{ cell }}</td> }</tr> }</tbody></table></div>
    </section>`,
  styles: `
    :host { display: grid; gap: 28px; }
    .flow { display: grid; gap: 12px; margin: 0; padding: 0; list-style: none; grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); }
    .flow li { padding: 12px; border: 1px solid var(--line); border-radius: 3px; }
    .flow code { display: block; margin-top: 8px; }
    mat-form-field.wide { width: 240px; }`,
})
export class EncryptionLab {
  protected readonly hex = toHex;
  protected readonly message = signal('Meet me at 9');
  protected readonly password = signal('correct horse battery');
  protected readonly receiverPassword = signal('correct horse battery');
  protected readonly box = signal<{ salt: Bytes; nonce: Bytes; data: Bytes } | null>(null);
  protected readonly opened = signal<{ ok: boolean; text: string } | null>(null);

  protected readonly contract = signal('I sell my bicycle for 100');
  private readonly keys = signal<CryptoKeyPair | null>(null);
  protected readonly signature = signal<Bytes | null>(null);
  private readonly rawKey = signal<Uint8Array>(new Uint8Array());
  protected readonly publicKey = computed(() => toHex(this.rawKey()));
  protected readonly verified = signal<{ ok: boolean; text: string } | null>(null);

  protected readonly overview = [
    ['Hash', 'No', 'None', 'Is this the same file?', 'SHA-256, SHA-3', 'MD5, SHA-1'],
    ['Password hash', 'No', 'None, but salt', 'Is this the right password?', 'Argon2, PBKDF2, bcrypt', 'Plain SHA-256'],
    ['Symmetric encryption', 'Yes', 'One shared key', 'Can others read it?', 'AES-GCM, ChaCha20', 'DES, RC4'],
    ['Key exchange', '', 'Two key pairs', 'How do strangers agree on a key?', 'X25519, ECDHE', 'RSA key exchange'],
    ['Signature', 'No', 'Private signs, public checks', 'Who wrote it?', 'Ed25519, ECDSA, RSA-PSS', 'RSA with SHA-1'],
  ];

  protected async encrypt() {
    const salt = crypto.getRandomValues(new Uint8Array(16));
    const nonce = crypto.getRandomValues(new Uint8Array(12));
    const key = await deriveKey(this.password(), salt);
    const data = new Uint8Array(await crypto.subtle.encrypt({ name: 'AES-GCM', iv: nonce }, key, encode(this.message())));
    this.box.set({ salt, nonce, data });
    this.opened.set(null);
  }

  protected async decrypt() {
    const box = this.box()!;
    try {
      const key = await deriveKey(this.receiverPassword(), box.salt);
      const plain = await crypto.subtle.decrypt({ name: 'AES-GCM', iv: box.nonce }, key, box.data);
      this.opened.set({ ok: true, text: `Decrypted: ${new TextDecoder().decode(plain)}` });
    } catch {
      this.opened.set({ ok: false, text: 'Refused. Either the password is wrong or somebody changed the data. The method cannot tell which, and shows nothing.' });
    }
  }

  protected tamper() {
    this.box.update((box) => {
      const data = box!.data.slice();
      data[0] ^= 1;
      return { ...box!, data };
    });
    this.opened.set(null);
  }

  protected async sign() {
    const algorithm = { name: 'ECDSA', namedCurve: 'P-256' };
    const keys = this.keys() ?? await crypto.subtle.generateKey(algorithm, false, ['sign', 'verify']);
    this.keys.set(keys);
    this.rawKey.set(new Uint8Array(await crypto.subtle.exportKey('raw', keys.publicKey)));
    this.signature.set(new Uint8Array(await crypto.subtle.sign({ name: 'ECDSA', hash: 'SHA-256' }, keys.privateKey, encode(this.contract()))));
    this.verified.set(null);
  }

  protected async verify() {
    const ok = await crypto.subtle.verify({ name: 'ECDSA', hash: 'SHA-256' }, this.keys()!.publicKey, this.signature()!, encode(this.contract()));
    this.verified.set({ ok, text: ok ? 'Valid. The owner of the private key signed exactly this text.' : 'Not valid. The text is not the one that was signed.' });
  }
}

async function deriveKey(password: string, salt: Bytes): Promise<CryptoKey> {
  const material = await crypto.subtle.importKey('raw', encode(password), 'PBKDF2', false, ['deriveKey']);
  return crypto.subtle.deriveKey(
    { name: 'PBKDF2', hash: 'SHA-256', salt, iterations: 210_000 }, material, { name: 'AES-GCM', length: 256 }, false, ['encrypt', 'decrypt']);
}
