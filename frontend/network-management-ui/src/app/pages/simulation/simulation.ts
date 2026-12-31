import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PageHeader } from '../../shared/ui';
import { AttackLab } from './attack-lab';
import { EncryptionLab } from './encryption-lab';
import { HashLab } from './hash-lab';
import { PasswordLab } from './password-lab';
import { PentestLab } from './pentest-lab';
import { TlsLab } from './tls-lab';

@Component({
  imports: [PageHeader, RouterLink, HashLab, PasswordLab, EncryptionLab, TlsLab, PentestLab, AttackLab],
  template: `
    <app-page-header title="Security simulation" text="Type something and see what happens to it, step by step" />
    <p class="safe"><strong>Simulation.</strong> Everything is calculated in this browser tab. Nothing is sent to an address you type, and nothing is stored. Still, do not enter a password that you really use.</p>

    <nav aria-label="Topics">
      @for (t of topics; track t.id) {
        <a routerLink="/simulation" [queryParams]="{ topic: t.id }" [class.active]="active() === t.id" [attr.aria-current]="active() === t.id ? 'true' : null">{{ t.label }}</a>
      }
    </nav>

    @switch (active()) {
      @case ('password') { <app-password-lab /> }
      @case ('encryption') { <app-encryption-lab /> }
      @case ('tls') { <app-tls-lab /> }
      @case ('pentest') { <app-pentest-lab /> }
      @case ('attacks') { <app-attack-lab /> }
      @default { <app-hash-lab /> }
    }`,
  styles: `
    .safe { max-width: 90ch; }
    nav { display: flex; flex-wrap: wrap; gap: 0 24px; border-bottom: 1px solid var(--line); }
    nav a { padding: 8px 0; margin-bottom: -1px; border-bottom: 3px solid transparent; color: var(--ink-2); text-decoration: none; }
    nav a:hover { color: var(--ink); }
    nav a.active { border-color: var(--blue); color: var(--ink); font-weight: 600; }
    @media (max-width: 600px) { nav { flex-wrap: nowrap; overflow-x: auto; } nav a { flex: none; } }`,
})
export class SimulationPage {
  /** From the address of the page, so a topic can be shared as a link. */
  readonly topic = input<string>();
  protected readonly topics = [
    { id: 'hash', label: 'Hash' },
    { id: 'password', label: 'Passwords and brute force' },
    { id: 'encryption', label: 'Encryption and signatures' },
    { id: 'tls', label: 'TLS and SSL' },
    { id: 'pentest', label: 'Penetration test' },
    { id: 'attacks', label: 'Web attacks and phishing' },
  ];
  protected active() {
    return this.topics.find((t) => t.id === this.topic())?.id ?? 'hash';
  }
}
