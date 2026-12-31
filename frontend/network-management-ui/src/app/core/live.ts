import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { catchError, of } from 'rxjs';
import { Filters } from './filters';
import { LiveHistory, LiveNotice, LivePacket, LivePoint } from './models';
import { Realtime } from './realtime';

const maxPoints = 300;
const maxPackets = 300;
/** Without news for this long, the last number says nothing about "now". */
const staleMs = 5000;

export interface SeenPacket extends LivePacket { id: number; collectorId: number; }

/** The traffic of every second, pushed by the server. Kept for five minutes in this tab. */
@Injectable({ providedIn: 'root' })
export class Live {
  private readonly filters = inject(Filters);
  private readonly history = signal<Record<number, LivePoint[]>>({});
  private readonly latest = signal<Record<number, { notice: LiveNotice; at: number }>>({});
  private readonly clock = signal(Date.now());
  private readonly seen = signal<SeenPacket[]>([]);
  private nextId = 1;

  constructor() {
    const realtime = inject(Realtime);

    inject(HttpClient).get<LiveHistory[]>('/api/v1/bandwidth/live').pipe(catchError(() => of([]))).subscribe((rows) => {
      this.history.update((current) => ({ ...Object.fromEntries(rows.map((r) => [r.collectorId, r.points])), ...current }));
      // The newest stored second counts as "now" until the first message arrives.
      this.latest.update((current) => ({
        ...Object.fromEntries(rows.map(({ collectorId, points }) => {
          const point = points[points.length - 1];
          return [collectorId, { notice: { collectorId, interfaceName: '', point, activeFlows: 0, topFlows: [], lastPackets: [] }, at: Date.parse(point.timeUtc) }];
        })),
        ...current,
      }));
    });

    realtime.on<LiveNotice>('live').subscribe((notice) => {
      const id = notice.collectorId;
      this.history.update((all) => ({ ...all, [id]: [...(all[id] ?? []), notice.point].slice(-maxPoints) }));
      this.latest.update((all) => ({ ...all, [id]: { notice, at: Date.now() } }));
      this.seen.update((all) => [
        ...notice.lastPackets.map((packet) => ({ ...packet, id: this.nextId++, collectorId: id })).reverse(), ...all,
      ].slice(0, maxPackets));
    });
    setInterval(() => this.clock.set(Date.now()), 1000);
  }

  private readonly current = computed(() => {
    const wanted = this.filters.collectorId();
    return Object.values(this.latest())
      .filter((entry) => this.clock() - entry.at < staleMs && (wanted === null || entry.notice.collectorId === wanted))
      .map((entry) => entry.notice);
  });

  /** False when no collector is capturing right now. */
  readonly isLive = computed(() => this.current().length > 0);
  readonly bitsIn = computed(() => sum(this.current(), (n) => n.point.bitsInPerSecond));
  readonly bitsOut = computed(() => sum(this.current(), (n) => n.point.bitsOutPerSecond));
  readonly packetsPerSecond = computed(() => sum(this.current(), (n) => n.point.packetsPerSecond));
  readonly activeFlows = computed(() => sum(this.current(), (n) => n.activeFlows));
  readonly flows = computed(() => this.current().flatMap((n) => n.topFlows.map((flow) => ({ ...flow, durationMs: 1000 })))
    .sort((a, b) => b.bytes - a.bytes).slice(0, 12));
  readonly packets = computed(() => {
    const wanted = this.filters.collectorId();
    return wanted === null ? this.seen() : this.seen().filter((packet) => packet.collectorId === wanted);
  });

  readonly points = computed(() => {
    const wanted = this.filters.collectorId();
    const all = Object.entries(this.history()).filter(([id]) => wanted === null || Number(id) === wanted).map(([, points]) => points);
    return all.length <= 1 ? all[0] ?? [] : addUp(all);
  });
}

const sum = <T>(rows: T[], value: (row: T) => number) => rows.reduce((total, row) => total + value(row), 0);

/** Collectors do not measure at the same moment, so their points are added per two seconds. */
export function addUp(histories: LivePoint[][]): LivePoint[] {
  const step = 2000;
  const slots = new Map<number, LivePoint>();

  for (const points of histories) {
    const own = new Map<number, LivePoint[]>();
    for (const point of points) {
      const slot = Math.floor(Date.parse(point.timeUtc) / step) * step;
      own.set(slot, [...(own.get(slot) ?? []), point]);
    }
    for (const [slot, group] of own) {
      const mean = (value: (p: LivePoint) => number) => sum(group, value) / group.length;
      const before = slots.get(slot);
      slots.set(slot, {
        timeUtc: new Date(slot).toISOString(),
        bitsInPerSecond: (before?.bitsInPerSecond ?? 0) + mean((p) => p.bitsInPerSecond),
        bitsOutPerSecond: (before?.bitsOutPerSecond ?? 0) + mean((p) => p.bitsOutPerSecond),
        packetsPerSecond: (before?.packetsPerSecond ?? 0) + mean((p) => p.packetsPerSecond),
        tcpBytes: (before?.tcpBytes ?? 0) + mean((p) => p.tcpBytes),
        udpBytes: (before?.udpBytes ?? 0) + mean((p) => p.udpBytes),
        icmpBytes: (before?.icmpBytes ?? 0) + mean((p) => p.icmpBytes),
        otherBytes: (before?.otherBytes ?? 0) + mean((p) => p.otherBytes),
      });
    }
  }

  return [...slots.entries()].sort(([a], [b]) => a - b).map(([, point]) => point);
}
