import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Filters } from './filters';
import { errorText, liveQuery } from './live-query';
import { Collector } from './models';
import { Realtime } from './realtime';

export interface Outcome { ok: boolean; message: string; }

const giveUpAfterMs = 15_000;

const virtual = /loopback|virtual|vethernet|vmware|docker|^lo$/i;

/** The adapter that the operator chose last, or the first connected one, if possible a real network card. */
export function usualAdapter(c: Collector): string | undefined {
  const connected = c.interfaces.filter((i) => i.isUp && i.addresses.length);
  return c.wantedInterface ?? (connected.find((i) => !virtual.test(i.description || i.name)) ?? connected[0])?.name;
}

export const adapterLabel = (c: Collector, name: string | null | undefined) =>
  c.interfaces.find((i) => i.name === name)?.description || name || 'no adapter';

/**
 * The one way to start and stop capture. The header button, the console and the
 * page "Network interfaces" all use it: the order goes to the API, the collector
 * picks it up at its next heartbeat and opens the adapter through Npcap.
 */
@Injectable({ providedIn: 'root' })
export class Capture {
  private readonly http = inject(HttpClient);
  private readonly filters = inject(Filters);
  readonly query = liveQuery<Collector[]>(
    () => ({ url: '/api/v1/network/collectors' }), { everyMs: 5000, on: inject(Realtime).on('collector') });
  readonly busy = signal(false);

  readonly collectors = computed(() => this.query.data() ?? []);
  /** The collector chosen on the pages, otherwise the first that is online. */
  readonly current = computed(() => {
    const all = this.collectors();
    return all.find((c) => c.id === this.filters.collectorId()) ?? all.find((c) => c.isOnline) ?? all[0];
  });

  start(c: Collector, adapter: string, filter: string | null): Promise<Outcome> {
    return this.order(c, 'start', { interfaceName: adapter, filter: filter?.trim() || null }, (now) => {
      if (now.lastError) return { ok: false, message: now.lastError };
      return now.isRunning && now.runningInterface === adapter
        ? { ok: true, message: `Capturing on ${adapterLabel(now, adapter)}${now.filter ? `, filter: ${now.filter}` : ''}.` } : null;
    });
  }

  stop(c: Collector): Promise<Outcome> {
    return this.order(c, 'stop', null, (now) => now.isRunning ? null : { ok: true, message: 'Capture stopped.' });
  }

  /** Sends the order, then waits until the collector itself reports what happened. */
  private async order(c: Collector, action: string, body: unknown, check: (now: Collector) => Outcome | null): Promise<Outcome> {
    this.busy.set(true);
    try {
      let seen = (await firstValueFrom(this.http.post<Collector>(`/api/v1/network/collectors/${c.id}/${action}`, body))).lastSeenUtc;
      let reports = 0;

      for (const end = Date.now() + giveUpAfterMs; Date.now() < end;) {
        await new Promise((resolve) => setTimeout(resolve, 700));
        const now = (await firstValueFrom(this.http.get<Collector[]>('/api/v1/network/collectors'))).find((x) => x.id === c.id);
        if (!now) break;
        if (now.lastSeenUtc !== seen) reports++;
        seen = now.lastSeenUtc;
        // The first report only fetches the order. The second one shows its result.
        const outcome = reports >= 2 ? check(now) : null;
        if (outcome) return outcome;
      }
      return { ok: false, message: 'The order is saved, but the collector has not confirmed it. Is it still running?' };
    } catch (error) {
      return { ok: false, message: errorText(error) };
    } finally {
      this.busy.set(false);
      this.query.refresh();
    }
  }
}
