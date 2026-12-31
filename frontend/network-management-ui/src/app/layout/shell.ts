import { BreakpointObserver } from '@angular/cdk/layout';
import { Component, OnDestroy, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenavModule } from '@angular/material/sidenav';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map, merge } from 'rxjs';
import { Actions } from '../core/actions';
import { Auth } from '../core/auth';
import { Capture, usualAdapter } from '../core/capture';
import { Live } from '../core/live';
import { liveQuery } from '../core/live-query';
import { Anomaly, Paged, SystemHealth } from '../core/models';
import { Realtime } from '../core/realtime';
import { Theme } from '../core/theme';
import { FormatPipe, words } from '../shared/format';
import { Status } from '../shared/ui';
import { Console } from './console';
import { parseSearch } from './search';

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet, RouterLink, RouterLinkActive, FormsModule, MatSidenavModule, MatIconModule, MatButtonModule,
    MatMenuModule, Status, FormatPipe, Console,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell implements OnDestroy {
  protected readonly auth = inject(Auth);
  protected readonly realtime = inject(Realtime);
  private readonly router = inject(Router);
  private readonly actions = inject(Actions);

  protected readonly live = inject(Live);
  protected readonly theme = inject(Theme);
  protected readonly capture = inject(Capture);
  protected readonly consoleOpen = signal(false);

  protected readonly groups = [
    { name: 'Monitor', links: [
      { path: '/overview', label: 'Overview' },
      { path: '/live', label: 'Live view' },
      { path: '/traffic', label: 'Traffic monitor' },
      { path: '/bandwidth', label: 'Bandwidth' },
      { path: '/connections', label: 'Connections' },
      { path: '/analytics', label: 'Traffic analytics' },
    ] },
    { name: 'Network', links: [
      { path: '/interfaces', label: 'Network interfaces' },
      { path: '/devices', label: 'Devices' },
    ] },
    { name: 'Security', links: [
      { path: '/anomalies', label: 'Anomaly detection' },
      { path: '/security', label: 'Security testing' },
      { path: '/simulation', label: 'Security simulation' },
    ] },
    { name: 'Platform', links: [
      { path: '/system', label: 'System monitoring' },
      { path: '/settings', label: 'Settings' },
    ] },
  ];

  protected readonly isNarrow = toSignal(
    inject(BreakpointObserver).observe('(max-width: 1000px)').pipe(map((state) => state.matches)), { requireSync: true });
  protected readonly search = signal('');

  protected readonly health = liveQuery<SystemHealth>(() => ({ url: '/api/v1/system/health' }), { everyMs: 20_000 });
  protected readonly alerts = liveQuery<Paged<Anomaly>>(
    () => ({ url: '/api/v1/anomalies', params: { onlyOpen: true, pageSize: 5 } }),
    { everyMs: 30_000, on: merge(this.realtime.on('anomaly'), this.router.events) });

  constructor() {
    void this.realtime.start();
    this.realtime.on<Anomaly>('anomaly').pipe(takeUntilDestroyed())
      .subscribe((anomaly) => this.actions.show(`${words(anomaly.type)}: ${anomaly.explanation}`, 8000));
  }

  ngOnDestroy() {
    void this.realtime.stop();
  }

  protected find() {
    const params = parseSearch(this.search());
    if (!params) {
      this.actions.show('Enter a full IP address or a port number.');
      return;
    }
    void this.router.navigate(['/connections'], { queryParams: params });
  }

  /** One click with the adapter and filter of last time. */
  protected async toggleCapture() {
    const c = this.capture.current();
    const adapter = c && usualAdapter(c);
    if (!c?.isOnline || !adapter) {
      // The console explains how to start the collector.
      this.consoleOpen.set(true);
      return;
    }
    const outcome = c.shouldRun ? await this.capture.stop(c) : await this.capture.start(c, adapter, c.filter);
    this.actions.show(outcome.message, outcome.ok ? 4000 : 8000);
  }

  protected logout() {
    this.auth.logout().subscribe(() => void this.router.navigate(['/login']));
  }
}
