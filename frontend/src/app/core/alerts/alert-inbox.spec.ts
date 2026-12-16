import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SILENT_ERRORS } from '../interceptors/http-error-interceptor';
import { AlertInbox } from './alert-inbox';
import { AlertsApi } from './alerts-api';

describe('AlertInbox (SPEC-0012 RF-15, RNF-3)', () => {
  let inbox: AlertInbox;
  let http: HttpTestingController;
  let visibility: 'visible' | 'hidden';

  beforeEach(() => {
    vi.useFakeTimers();
    visibility = 'visible';
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    inbox = TestBed.inject(AlertInbox);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    inbox.stop();
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  const count = (n: number) => http.expectOne('/api/v1/alerts/unread-count').flush({ count: n });
  const sources = () =>
    http.expectOne('/api/v1/alerts/sources').flush([{ key: 'security-scans', name: 'Escaneos' }]);

  it('does not poll without sources', () => {
    inbox.start();
    http.expectOne('/api/v1/alerts/sources').flush([]);
    vi.advanceTimersByTime(180_000);

    http.expectNone('/api/v1/alerts/unread-count');
    expect(inbox.enabled()).toBe(false);
  });

  it('knows the sources were loaded only once they answered, also when there are none', () => {
    inbox.start();
    expect(inbox.sourcesLoaded()).toBe(false);
    http.expectOne('/api/v1/alerts/sources').flush([]);
    expect(inbox.sourcesLoaded()).toBe(true);
  });

  it('CA-10: polls every 60 s only while the tab is visible and resumes when it is shown', () => {
    inbox.start();
    sources();
    count(3);
    expect(inbox.enabled()).toBe(true);
    expect(inbox.unreadCount()).toBe(3);

    vi.advanceTimersByTime(60_000);
    count(4);
    expect(inbox.unreadCount()).toBe(4);

    visibility = 'hidden';
    vi.advanceTimersByTime(120_000);
    http.expectNone('/api/v1/alerts/unread-count');

    visibility = 'visible';
    document.dispatchEvent(new Event('visibilitychange'));
    count(7);
    expect(inbox.unreadCount()).toBe(7);
  });

  it('CA-10: keeps the last count and the cycle on an error', () => {
    inbox.start();
    sources();
    count(3);

    vi.advanceTimersByTime(60_000);
    http
      .expectOne('/api/v1/alerts/unread-count')
      .flush(null, { status: 500, statusText: 'Server Error' });
    expect(inbox.unreadCount()).toBe(3);

    // The cycle goes on after the failure.
    vi.advanceTimersByTime(60_000);
    const next = http.expectOne('/api/v1/alerts/unread-count');
    next.flush({ count: 5 });
    expect(inbox.unreadCount()).toBe(5);
  });

  it('retries the sources after a failure, on the next cycle and on a new start()', () => {
    inbox.start();
    http
      .expectOne('/api/v1/alerts/sources')
      .flush(null, { status: 500, statusText: 'Server Error' });
    expect(inbox.enabled()).toBe(false);

    vi.advanceTimersByTime(60_000);
    http
      .expectOne('/api/v1/alerts/sources')
      .flush(null, { status: 500, statusText: 'Server Error' });

    inbox.start();
    sources();
    count(2);
    expect(inbox.enabled()).toBe(true);
    expect(inbox.unreadCount()).toBe(2);
  });

  it("CA-10: the polling requests ask the interceptor for silence; the person's own actions do not", () => {
    const api = TestBed.inject(AlertsApi);
    api.sources().subscribe();
    api.unreadCount().subscribe();
    expect(http.expectOne('/api/v1/alerts/sources').request.context.get(SILENT_ERRORS)).toBe(true);
    expect(http.expectOne('/api/v1/alerts/unread-count').request.context.get(SILENT_ERRORS)).toBe(
      true,
    );

    api.list({ state: 'unread' }, 1, 10).subscribe();
    api.markRead('a1').subscribe();
    api.markUnread('a1').subscribe();
    api.readAll({ state: 'unread' }).subscribe();
    for (const request of http.match(() => true)) {
      expect(request.request.context.get(SILENT_ERRORS), request.request.url).toBe(false);
    }
  });

  it('refresh counts now', () => {
    inbox.start();
    sources();
    count(1);
    inbox.refresh();
    count(0);
    expect(inbox.unreadCount()).toBe(0);
  });

  it('stop clears the timer and the listener', () => {
    const remove = vi.spyOn(document, 'removeEventListener');
    inbox.start();
    sources();
    count(1);
    inbox.stop();

    vi.advanceTimersByTime(180_000);
    document.dispatchEvent(new Event('visibilitychange'));
    http.expectNone('/api/v1/alerts/unread-count');
    expect(remove).toHaveBeenCalledWith('visibilitychange', expect.any(Function));
  });
});
