import { Injectable, computed, signal } from '@angular/core';
import { Params } from './live-query';

export const ranges = [
  { minutes: 5, label: 'Last 5 minutes' },
  { minutes: 15, label: 'Last 15 minutes' },
  { minutes: 60, label: 'Last hour' },
  { minutes: 360, label: 'Last 6 hours' },
  { minutes: 1440, label: 'Last 24 hours' },
  { minutes: 10080, label: 'Last 7 days' },
];

/** The period and collector stay the same when you move between pages. */
@Injectable({ providedIn: 'root' })
export class Filters {
  readonly minutes = signal(15);
  readonly custom = signal<{ from: string; to: string } | null>(null);
  readonly collectorId = signal<number | null>(null);

  readonly params = computed<Params>(() => {
    const custom = this.custom();
    return {
      collectorId: this.collectorId(),
      ...(custom ? { from: new Date(custom.from).toISOString(), to: new Date(custom.to).toISOString() } : { minutes: this.minutes() }),
    };
  });
}
