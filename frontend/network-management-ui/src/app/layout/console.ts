import { Component, ElementRef, OnInit, afterRenderEffect, inject, output, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Capture, adapterLabel, usualAdapter } from '../core/capture';
import { Filters } from '../core/filters';
import { Live } from '../core/live';
import { Collector } from '../core/models';
import { formatBytes } from '../shared/format';
import { help, parseCommand } from './commands';

type Line = { text: string; kind: '' | 'typed' | 'good' | 'bad' };
const maxLines = 500;

/** Capture by typing. Each command calls the same service as the buttons. */
@Component({
  selector: 'app-console',
  imports: [MatButtonModule, MatIconModule],
  template: `
    <section aria-label="Capture console" (keydown.escape)="closed.emit()">
      <header>
        <strong>Capture console</strong>
        <span class="grow"></span>
        <button mat-icon-button type="button" aria-label="Close console" (click)="closed.emit()"><mat-icon>close</mat-icon></button>
      </header>
      <div class="lines" #screen role="log" tabindex="0" aria-label="Output">
        @for (line of lines(); track $index) { <div [class]="line.kind">{{ line.text }}</div> }
      </div>
      <form (submit)="$event.preventDefault(); run(input.value); input.value = ''">
        <span aria-hidden="true">&gt;</span>
        <input #input aria-label="Command" placeholder="start, stop, help" autocomplete="off" autocapitalize="off" spellcheck="false" maxlength="600"
               (keydown.arrowup)="$event.preventDefault(); recall(-1)" (keydown.arrowdown)="$event.preventDefault(); recall(1)">
      </form>
    </section>`,
  styles: `
    section { display: flex; flex-direction: column; height: min(320px, 45dvh); background: var(--term); color: #d5dfee; border-top: 1px solid var(--line); }
    header { display: flex; align-items: center; padding: 0 8px 0 24px; button { color: #d5dfee; } }
    .lines { flex: 1; min-height: 0; overflow: auto; padding: 0 24px; font: 13px/1.6 var(--mono); white-space: pre-wrap; overflow-wrap: anywhere; }
    .typed { color: #8fbaff; } .good { color: #7fdc92; } .bad { color: #ff9d9a; }
    form { display: flex; gap: 8px; align-items: center; padding: 6px 24px 12px; font: 13px/1.6 var(--mono); }
    form:focus-within { background: rgb(255 255 255 / .05); }
    input { flex: 1; min-width: 0; height: 32px; border: 0; outline: 0; background: none; color: #fff; font: inherit; &::placeholder { color: #8d9cb4; } }
    @media (max-width: 800px) { header { padding-left: 12px; } .lines, form { padding-left: 12px; padding-right: 12px; } input { font-size: 16px; } }`,
})
export class Console implements OnInit {
  readonly closed = output();
  private readonly capture = inject(Capture);
  private readonly live = inject(Live);
  private readonly filters = inject(Filters);
  private readonly input = viewChild.required<ElementRef<HTMLInputElement>>('input');
  private readonly screen = viewChild.required<ElementRef<HTMLElement>>('screen');
  protected readonly lines = signal<Line[]>([]);
  private readonly typed: string[] = [];
  private position = 0;

  constructor() {
    afterRenderEffect(() => {
      this.lines();
      const screen = this.screen().nativeElement;
      screen.scrollTop = screen.scrollHeight;
    });
  }

  ngOnInit() {
    this.print('Type "help" to see all commands.');
    if (this.capture.query.data() && !this.capture.current()?.isOnline) this.explainOffline();
    setTimeout(() => this.input().nativeElement.focus());
  }

  protected recall(step: number) {
    this.position = Math.min(Math.max(this.position + step, 0), this.typed.length);
    this.input().nativeElement.value = this.typed[this.position] ?? '';
  }

  protected async run(line: string) {
    if (!line.trim()) return;
    this.typed.push(line);
    this.position = this.typed.length;
    this.print(`> ${line}`, 'typed');

    const command = parseCommand(line);
    if (command.name === 'error') return this.print(command.message, 'bad');
    if (command.name === 'clear') return this.lines.set([]);
    if (command.name === 'help') return help.forEach(([usage, text]) => this.print(`${usage.padEnd(26)}${text}`));
    if (command.name === 'packets') return this.showPackets(command.count);

    const collectors = this.capture.collectors();
    const c = this.capture.current();
    if (!c) return this.explainOffline();

    switch (command.name) {
      case 'status':
        return collectors.forEach((x, i) => this.print(`${x.id === c.id ? '*' : ' '} ${i + 1}  ${x.name}: ${describe(x)}`));
      case 'use': {
        const chosen = collectors[command.collector - 1];
        if (!chosen) return this.print('There is no collector with this number. "status" lists them.', 'bad');
        this.filters.collectorId.set(chosen.id);
        return this.print(`Commands now go to ${chosen.name}. The pages show only its traffic.`, 'good');
      }
      case 'adapters':
        return c.interfaces.forEach((i, n) => this.print(
          `${i.name === c.wantedInterface ? '*' : ' '} ${String(n + 1).padEnd(3)} ${i.description || i.name}  ${i.addresses.join(', ')}${i.isUp ? '' : '  (disconnected)'}`));
    }

    if (!c.isOnline) return this.explainOffline();
    if (this.capture.busy()) return this.print('The last order is still on its way. Try again in a moment.', 'bad');

    if (command.name === 'stop') {
      this.print('Sent to the collector...');
      return this.show(await this.capture.stop(c));
    }

    if (command.name !== 'start' && command.name !== 'filter') return;
    if (command.name === 'filter' && !c.shouldRun) return this.print('Nothing is being captured. Use: start [adapter] [filter]', 'bad');
    const adapter = command.name === 'start' && command.adapter !== null ? c.interfaces[command.adapter - 1]?.name : usualAdapter(c);
    if (!adapter) return this.print('There is no such adapter. "adapters" lists them.', 'bad');
    this.print(`Sent to the collector: ${adapterLabel(c, adapter)}...`);
    this.show(await this.capture.start(c, adapter, command.filter));
  }

  private show(outcome: { ok: boolean; message: string }) {
    this.print(outcome.message, outcome.ok ? 'good' : 'bad');
  }

  private showPackets(count: number) {
    const packets = this.live.packets().slice(0, count).reverse();
    if (!packets.length) return this.print('No packets yet. This tab collects them while it is open.');
    for (const p of packets)
      this.print(`${new Date(p.timeUtc).toLocaleTimeString('en-GB')}  ${p.protocol.padEnd(5)}${end(p.sourceIp, p.sourcePort)} -> ${end(p.destinationIp, p.destinationPort)}  ${formatBytes(p.length)}  ${p.info ?? ''}`);
  }

  private explainOffline() {
    this.print('The collector is not running. A website cannot start programs on your computer, so start it once:', 'bad');
    this.print('  deploy\\scripts\\start.ps1                in PowerShell, runs until you close the window');
    this.print('  deploy\\scripts\\install-collector.ps1    in PowerShell as administrator, then it always runs with Windows');
  }

  private print(text: string, kind: Line['kind'] = '') {
    this.lines.update((all) => [...all, { text, kind }].slice(-maxLines));
  }
}

const end = (ip: string, port: number) => port ? `${ip.includes(':') ? `[${ip}]` : ip}:${port}` : ip;

function describe(c: Collector) {
  if (!c.isOnline) return 'offline';
  if (c.isRunning) return `capturing on ${adapterLabel(c, c.runningInterface)}, filter: ${c.filter ?? 'none'}, missed packets: ${c.packetsDropped}`;
  return c.lastError && c.shouldRun ? `error: ${c.lastError}` : c.shouldRun ? 'starting' : 'stopped';
}
