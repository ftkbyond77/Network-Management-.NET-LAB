import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Signal, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { EMPTY, Observable, Subject, auditTime, catchError, filter, map, merge, of, switchMap, timer } from 'rxjs';

export type Params = Record<string, string | number | boolean | null | undefined>;
export interface Request { url: string; params?: Params; }

export interface LiveQuery<T> {
  data: Signal<T | undefined>;
  error: Signal<string | undefined>;
  loading: Signal<boolean>;
  refresh(): void;
}

/** Leaves out empty values, so they do not reach the server as "null". */
export function cleanParams(params: Params = {}): Record<string, string> {
  return Object.fromEntries(Object.entries(params)
    .filter(([, value]) => value !== null && value !== undefined && value !== '')
    .map(([key, value]) => [key, String(value)]));
}

/** The message for people from an RFC 9457 problem response. */
export function errorText(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) return 'Something went wrong.';
  if (error.status === 0 || error.status === 502 || error.status === 504)
    return 'The server cannot be reached. Check that the API is running.';
  if (error.status === 403) return 'Your role does not allow this.';
  if (error.status === 429) return 'Too many requests. Wait a minute and try again.';
  const problem = error.error as { title?: string; detail?: string; errors?: Record<string, string[]> } | null;
  const fields = Object.values(problem?.errors ?? {}).flat();
  return fields.length ? fields.join(' ') : problem?.detail ?? problem?.title ?? `The server answered ${error.status}.`;
}

/**
 * Loads data, and loads it again when the request changes, on a timer, or when
 * something happens. The last good data stays on screen meanwhile.
 */
export function liveQuery<T>(
  request: () => Request | null, options: { everyMs?: number; on?: Observable<unknown> } = {},
): LiveQuery<T> {
  const http = inject(HttpClient);
  const data = signal<T | undefined>(undefined);
  const error = signal<string | undefined>(undefined);
  const loading = signal(true);
  const manual = new Subject<void>();
  const everyMs = options.everyMs ?? 5_000;

  toObservable(computed(request, { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) })).pipe(
    switchMap((current) => {
      if (!current) {
        data.set(undefined);
        loading.set(false);
        return EMPTY;
      }
      loading.set(true);
      return merge(
        everyMs > 0 ? timer(0, everyMs) : timer(0),
        (options.on ?? EMPTY).pipe(auditTime(250)),
        manual,
      ).pipe(
        // A tab in the background does not need new data.
        filter((_, index) => index === 0 || !document.hidden),
        switchMap(() => http.get<T>(current.url, { params: cleanParams(current.params) }).pipe(
          map((value) => ({ value, problem: undefined as string | undefined })),
          catchError((failure) => of({ value: undefined, problem: errorText(failure) })),
        )),
      );
    }),
    takeUntilDestroyed(),
  ).subscribe(({ value, problem }) => {
    if (!problem) data.set(value);
    error.set(problem);
    loading.set(false);
  });

  return { data, error, loading, refresh: () => manual.next() };
}
