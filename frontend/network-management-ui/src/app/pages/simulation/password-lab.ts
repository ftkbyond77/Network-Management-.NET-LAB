import { Component, OnDestroy, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { checkPassword, commonPasswords, formatLongTime, guessAt, secondsToGuess } from './tools';

const letters = 'abcdefghijklmnopqrstuvwxyz';

@Component({
  selector: 'app-password-lab',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSlideToggleModule],
  template: `
    <section class="card stack">
      <header><h2>How long would this password last?</h2></header>
      <mat-form-field class="field short"><mat-label>Example password</mat-label><input matInput autocomplete="off" [(ngModel)]="password"></mat-form-field>
      <dl class="facts"><dt>Length</dt><dd>{{ strength().length }} characters from a set of {{ strength().alphabet }}</dd>
        <dt>Combinations</dt><dd>{{ strength().alphabet }}<sup>{{ strength().length }}</sup>, about 2<sup>{{ strength().bits.toFixed(0) }}</sup></dd></dl>
      @if (strength().weakness; as weakness) { <p class="notice bad"><span class="material-icons-outlined" aria-hidden="true">error</span>{{ weakness }} The times below do not apply.</p> }
      <div class="table-wrap"><table class="data"><thead><tr><th>Attack</th><th class="num">Guesses per second</th><th class="num">Average time</th><th>Why</th></tr></thead>
        <tbody>@for (a of attackers; track a.name) {
          <tr><td>{{ a.name }}</td><td class="num">{{ a.speedText }}</td><td class="num"><strong>{{ strength().weakness ? 'found early' : time(a.speed) }}</strong></td><td class="wrap muted">{{ a.why }}</td></tr> }</tbody></table></div>
      <p class="learn">Speeds are rough orders of magnitude for one modern graphics card. They hold for random passwords only. Add characters rather than symbols: each extra letter multiplies the work by 26, and four random words beat a short complicated password.</p>
    </section>

    <div class="grid">
      <section class="card w6 stack">
        <header><h2>Brute force, live</h2></header>
        <p class="muted">Your browser really tries every combination of small letters, in order, and compares.</p>
        <form class="row" (ngSubmit)="run()">
          <mat-form-field class="compact"><mat-label>1 to 5 small letters</mat-label><input matInput name="secret" autocomplete="off" maxlength="5" [(ngModel)]="secret"></mat-form-field>
          @if (running()) { <button mat-stroked-button type="button" (click)="stop()">Stop</button> }
          @else { <button mat-flat-button type="submit" [disabled]="!isValid()">Start attack</button> }
        </form>
        <p class="guess mono" aria-live="off">{{ guess() || 'a' }}</p>
        <p aria-live="polite">{{ outcome() }}</p>
        <dl class="facts"><dt>Tries</dt><dd>{{ tries().toLocaleString('en-US') }}</dd><dt>Speed</dt><dd>{{ speed().toLocaleString('en-US') }} per second</dd></dl>
        <p class="learn">Try "cat", then "zebra". Two more letters mean about 26 × 26 times as many combinations.</p>
      </section>

      <section class="card w6 stack">
        <header><h2 class="grow">Attack on a sign-in page</h2><mat-slide-toggle [ngModel]="lockout()" (ngModelChange)="lockout.set($event); resetLogin()">Lock after 5 wrong tries</mat-slide-toggle></header>
        <p class="muted">A made-up account "alice" has the password "sunshine". The attacker works through a list of common passwords.</p>
        <div><button mat-flat-button type="button" [disabled]="attacking()" (click)="attackLogin()">Start attack</button></div>
        <ol class="term" aria-label="Log of the sign-in page">@for (line of log(); track $index) { <li [class]="line.kind">{{ line.text }}</li> } @empty { <li>Waiting for sign-ins</li> }</ol>
        <p class="learn">This is what an administrator sees in the log. This platform locks an account for 15 minutes after 5 wrong tries, limits sign-ins per address, and offers a second factor. A code from the phone stops the attacker even with the right password.</p>
      </section>
    </div>`,
  styles: `
    :host { display: grid; gap: 28px; } .w6 { align-content: start; } .short { max-width: 340px; }
    .guess { font-size: 40px; letter-spacing: .15em; padding: 12px; text-align: center; border-radius: 3px; background: var(--inset); }`,
})
export class PasswordLab implements OnDestroy {
  protected readonly password = signal('Tr7k#mQz');
  protected readonly strength = computed(() => checkPassword(this.password()));
  protected readonly attackers = [
    { name: 'Sign-in page with lockout', speed: 5 / 900, speedText: '5 per 15 min', why: 'The account is locked after 5 wrong tries.' },
    { name: 'Sign-in page without limits', speed: 100, speedText: '100', why: 'Only the network and the server slow the attacker down.' },
    { name: 'Stolen database, PBKDF2', speed: 2e4, speedText: 'about 20 thousand', why: 'A slow hash with 210,000 rounds, as in this platform.' },
    { name: 'Stolen database, plain SHA-256', speed: 2e10, speedText: 'about 20 billion', why: 'Fast hashes are made for files, not for passwords.' },
  ];

  protected readonly secret = signal('cat');
  protected readonly isValid = computed(() => /^[a-z]{1,5}$/.test(this.secret()));
  protected readonly running = signal(false);
  protected readonly guess = signal('');
  protected readonly tries = signal(0);
  protected readonly speed = signal(0);
  protected readonly outcome = signal('');
  private frame = 0;

  protected readonly lockout = signal(true);
  protected readonly attacking = signal(false);
  protected readonly log = signal<{ text: string; kind: string }[]>([]);
  private timer = 0;

  protected time(guessesPerSecond: number) {
    return this.password() ? formatLongTime(secondsToGuess(this.strength().bits, guessesPerSecond)) : '';
  }

  protected run() {
    if (!this.isValid()) return;
    const secret = this.secret();
    const start = performance.now();
    let index = 0;
    this.running.set(true);
    this.outcome.set('');

    const step = () => {
      const until = performance.now() + 12;
      let guess = '';
      let found = false;
      // Works for a few milliseconds, then lets the browser draw.
      while (!found && performance.now() < until)
        for (let i = 0; i < 500 && !found; i++) found = (guess = guessAt(index++, letters)) === secret;

      const seconds = (performance.now() - start) / 1000;
      this.guess.set(guess);
      this.tries.set(index);
      this.speed.set(Math.round(index / Math.max(seconds, 0.001)));
      if (found) {
        this.running.set(false);
        this.outcome.set(`Found "${secret}" after ${seconds < 0.1 ? 'less than 0.1' : seconds.toFixed(1)} seconds.`);
      } else this.frame = requestAnimationFrame(step);
    };
    step();
  }

  protected stop() {
    cancelAnimationFrame(this.frame);
    this.running.set(false);
    this.outcome.set('Stopped.');
  }

  protected attackLogin() {
    this.resetLogin();
    this.attacking.set(true);
    let count = 0;

    this.timer = window.setInterval(() => {
      const guess = commonPasswords[count++];
      const add = (text: string, kind = '') => this.log.update((all) => [...all, { text, kind }]);

      if (this.lockout() && count > 5) {
        add('Account "alice" is locked for 15 minutes. Further tries are refused without checking.', 'good');
        return this.endAttack();
      }
      if (guess === 'sunshine') {
        add(`Try ${count}: password "${guess}" accepted. The attacker is in.`, 'bad');
        return this.endAttack();
      }
      add(`Try ${count}: wrong password for "alice" from 203.0.113.50`);
    }, 220);
  }

  protected resetLogin() {
    this.endAttack();
    this.log.set([]);
  }

  private endAttack() {
    clearInterval(this.timer);
    this.attacking.set(false);
  }

  ngOnDestroy() {
    cancelAnimationFrame(this.frame);
    clearInterval(this.timer);
  }
}
