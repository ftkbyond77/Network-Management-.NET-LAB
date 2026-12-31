import { Component, computed, effect, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { HashName, differentBits, hash, toHex } from './tools';

@Component({
  selector: 'app-hash-lab',
  imports: [FormsModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatSlideToggleModule],
  template: `
    <section class="card stack">
      <header><h2 class="grow">A fingerprint of any text</h2>
        <mat-form-field class="compact"><mat-label>Method</mat-label><mat-select [(ngModel)]="method">
          @for (m of methods; track m) { <mat-option [value]="m">{{ m }}</mat-option> }</mat-select></mat-form-field></header>
      <div class="grid">
        <div class="w6"><mat-form-field class="field"><mat-label>Text A</mat-label><input matInput [(ngModel)]="a"></mat-form-field>
          <p class="hash" aria-label="Hash of text A">{{ hex(hashA()) }}</p></div>
        <div class="w6"><mat-form-field class="field"><mat-label>Text B</mat-label><input matInput [(ngModel)]="b"></mat-form-field>
          <p class="hash" aria-label="Hash of text B">{{ hex(hashB()) }}</p></div>
      </div>
      <div><strong>{{ changed() }} of {{ bits().length }} bits differ ({{ percent() }}%)</strong>
        <div class="bits" role="img" [attr.aria-label]="changed() + ' of ' + bits().length + ' bits differ'">
          @for (bit of bits(); track $index) { <i [class.on]="bit"></i> }</div>
        <p class="muted">One square per bit. Blue means that A and B differ there.</p></div>
      <p class="learn">Change a single letter: about half of all bits change, so similar texts have unrelated hashes. The length never changes, and nobody can calculate the text back from the hash.
        @if (method() === 'SHA-1') { <strong> SHA-1 is broken: since 2017 people can create two files with the same SHA-1 hash. Do not use it for signatures.</strong> }
        Used for: checking downloads, digital signatures, Git commits, and storing passwords (with extra protection, see below).</p>
    </section>

    <section class="card stack">
      <header><h2 class="grow">Why stored passwords need salt</h2><mat-slide-toggle [(ngModel)]="useSalt">Use salt</mat-slide-toggle></header>
      <mat-form-field class="field short"><mat-label>Password that both people chose</mat-label><input matInput [(ngModel)]="password"></mat-form-field>
      <div class="table-wrap"><table class="data"><thead><tr><th>User</th><th>Salt (random, not secret)</th><th>Stored hash</th></tr></thead>
        <tbody>@for (row of stored(); track row.user) { <tr><td>{{ row.user }}</td><td class="mono">{{ row.salt || 'none' }}</td><td class="mono wrap break">{{ row.hash }}</td></tr> }</tbody></table></div>
      <p class="learn">@if (useSalt()) { Same password, different hashes. A thief of this table has to attack every user separately, and lists calculated in advance are useless. }
        @else { Same password, same hash. A thief sees at once who shares a password, and looks the hash up in a list calculated in advance. }
        This platform stores passwords with salt and 210,000 rounds of PBKDF2, which makes every single guess slow.</p>
    </section>`,
  styles: `
    :host { display: grid; gap: 28px; }
    .hash { font-family: var(--mono); font-size: 13px; overflow-wrap: anywhere; margin-top: 10px; padding: 10px 12px; border-radius: 3px; background: var(--inset); }
    .bits { display: grid; grid-template-columns: repeat(auto-fill, minmax(12px, 1fr)); gap: 3px; margin: 10px 0 8px; }
    .bits i { aspect-ratio: 1; max-height: 16px; border-radius: 3px; background: var(--track); transition: background .25s; }
    .bits i.on { background: var(--series-1); }
    .short { max-width: 340px; } .break { overflow-wrap: anywhere; }`,
})
export class HashLab {
  protected readonly methods: HashName[] = ['SHA-256', 'SHA-384', 'SHA-512', 'SHA-1'];
  protected readonly method = signal<HashName>('SHA-256');
  protected readonly a = signal('Transfer 100 to Alice');
  protected readonly b = signal('Transfer 900 to Alice');
  protected readonly hashA = signal<Uint8Array>(new Uint8Array());
  protected readonly hashB = signal<Uint8Array>(new Uint8Array());
  protected readonly bits = computed(() => differentBits(this.hashA(), this.hashB()));
  protected readonly changed = computed(() => this.bits().filter(Boolean).length);
  protected readonly percent = computed(() => Math.round(100 * this.changed() / Math.max(1, this.bits().length)));
  protected readonly hex = toHex;

  protected readonly password = signal('sunshine');
  protected readonly useSalt = signal(true);
  protected readonly stored = signal<{ user: string; salt: string; hash: string }[]>([]);
  private readonly salts = ['alice', 'bob'].map((user) => ({ user, salt: toHex(crypto.getRandomValues(new Uint8Array(8))) }));

  constructor() {
    effect((onCleanup) => {
      let isOld = false;
      onCleanup(() => isOld = true);
      const method = this.method();
      void Promise.all([hash(method, this.a()), hash(method, this.b())]).then(([a, b]) => {
        if (isOld) return;
        this.hashA.set(a);
        this.hashB.set(b);
      });
    });
    effect((onCleanup) => {
      let isOld = false;
      onCleanup(() => isOld = true);
      const [password, useSalt] = [this.password(), this.useSalt()];
      void Promise.all(this.salts.map(async ({ user, salt }) => ({
        user, salt: useSalt ? salt : '', hash: toHex(await hash('SHA-256', (useSalt ? salt : '') + password)),
      }))).then((rows) => isOld || this.stored.set(rows));
    });
  }
}
