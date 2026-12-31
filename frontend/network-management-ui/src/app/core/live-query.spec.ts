import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LiveQuery, cleanParams, errorText, liveQuery } from './live-query';

describe('liveQuery', () => {
  const minutes = signal(60);
  let http: HttpTestingController;
  let query: LiveQuery<string>;

  beforeEach(() => {
    vi.useFakeTimers();
    minutes.set(60);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    query = TestBed.runInInjectionContext(() =>
      liveQuery<string>(() => ({ url: '/x', params: { minutes: minutes() } }), { everyMs: 1000 }));
    TestBed.tick();
    vi.advanceTimersByTime(0);
  });
  afterEach(() => {
    TestBed.resetTestingModule();
    vi.useRealTimers();
  });

  it('keeps the last good data when a later request fails, and recovers', () => {
    http.expectOne('/x?minutes=60').flush('"first"');
    expect(query.data()).toBe('"first"');

    vi.advanceTimersByTime(1000);
    http.expectOne('/x?minutes=60').flush(null, { status: 502, statusText: 'Bad gateway' });
    expect(query.data()).toBe('"first"');
    expect(query.error()).toContain('cannot be reached');

    query.refresh();
    http.expectOne('/x?minutes=60').flush('"second"');
    expect(query.data()).toBe('"second"');
    expect(query.error()).toBeUndefined();
  });

  it('drops an answer that arrives after the filter changed', () => {
    const old = http.expectOne('/x?minutes=60');
    minutes.set(15);
    TestBed.tick();
    vi.advanceTimersByTime(0);

    expect(old.cancelled).toBe(true);
    http.expectOne('/x?minutes=15').flush('"new"');
    expect(query.data()).toBe('"new"');
  });
});

describe('errorText', () => {
  const problem = (status: number, error: unknown) => errorText(new HttpErrorResponse({ status, error }));

  it('prefers the messages of single fields', () => {
    expect(problem(400, { title: 'Not valid.', errors: { ip: ['Enter an address.'] } })).toBe('Enter an address.');
    expect(problem(409, { title: 'Exists already.' })).toBe('Exists already.');
    expect(problem(500, null)).toBe('The server answered 500.');
    expect(problem(403, null)).toContain('role');
  });
});

it('leaves empty parameters out but keeps zero and false', () => {
  expect(cleanParams({ a: null, b: undefined, c: '', d: 0, e: false })).toEqual({ d: '0', e: 'false' });
});
