import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertItem } from '../../core/alerts/alerts.models';
import { Component } from '@angular/core';
import { AlertBell } from './alert-bell';

@Component({ template: '' })
class Blank {}

const alertOf = (n: number, patch: Partial<AlertItem> = {}): AlertItem => ({
  id: `a${n}`,
  source: 'security-scans',
  sourceName: 'Escaneos',
  type: 'finding',
  severity: 'high',
  title: `Alerta ${n}`,
  message: 'Mensaje',
  link: '/s/runs/1?tab=ports#cert',
  createdAt: '2026-12-16T10:00:00Z',
  notifiedAt: '2026-12-16T10:00:00Z',
  notifyCount: 1,
  read: false,
  resolvedAt: null,
  ...patch,
});

describe('AlertBell (SPEC-0012 RF-12, RF-13, RNF-2)', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<AlertBell>;
  const el = () => fixture.nativeElement as HTMLElement;
  const overlay = () => document.querySelector('.cdk-overlay-container') as HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: '**', component: Blank }]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AlertBell);
  });

  afterEach(() => {
    fixture.destroy();
    http.verify();
  });

  const boot = async (sources: { key: string; name: string }[], count = 0) => {
    fixture.detectChanges();
    http.expectOne('/api/v1/alerts/sources').flush(sources);
    if (sources.length) http.expectOne('/api/v1/alerts/unread-count').flush({ count });
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const open = async (items: AlertItem[]) => {
    el().querySelector<HTMLButtonElement>('button')!.click();
    fixture.detectChanges();
    http
      .expectOne((r) => r.url === '/api/v1/alerts')
      .flush({ items, page: 1, pageSize: 10, total: items.length });
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: items.length });
    await fixture.whenStable();
    fixture.detectChanges();
  };

  it('CA-8: is hidden without alert sources', async () => {
    await boot([]);
    expect(el().querySelector('button')).toBeNull();
  });

  it('CA-8: shows the count and its accessible label', async () => {
    await boot([{ key: 'security-scans', name: 'Escaneos' }], 5);
    expect(el().querySelector('button')!.getAttribute('aria-label')).toBe('5 alertas sin leer');
    expect(el().querySelector('[aria-live="polite"]')!.textContent).toContain('5 alertas sin leer');
    expect(el().querySelector('.mat-badge-content')!.textContent).toBe('5');
  });

  it('CA-8: says none unread at zero', async () => {
    await boot([{ key: 'security-scans', name: 'Escaneos' }], 0);
    expect(el().querySelector('button')!.getAttribute('aria-label')).toBe(
      'Alertas, ninguna sin leer',
    );
  });

  it('CA-8: lists the 10 latest unread alerts', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-16T12:00:00Z'));
    try {
      await boot([{ key: 'security-scans', name: 'Escaneos' }], 10);
      el().querySelector<HTMLButtonElement>('button')!.click();
      fixture.detectChanges();
      const request = http.expectOne((r) => r.url === '/api/v1/alerts');
      expect(request.request.params.get('state')).toBe('unread');
      expect(request.request.params.get('pageSize')).toBe('10');
      const items = Array.from({ length: 10 }, (_, i) => alertOf(i));
      request.flush({ items, page: 1, pageSize: 10, total: 25 });
      http.expectOne('/api/v1/alerts/unread-count').flush({ count: 25 });
      await fixture.whenStable();
      fixture.detectChanges();

      const rows = overlay().querySelectorAll('a[mat-menu-item]');
      expect(rows).toHaveLength(11); // 10 alerts + "Ver todas"
      expect(rows[0].textContent).toContain('Alerta 0');
      expect(rows[0].textContent).toContain('Alta');
      expect(rows[0].textContent).toContain('Escaneos');
      expect(rows[0].textContent).toContain('hace 2 horas');
      expect(overlay().textContent).toContain('Marcar todas como leídas');
      expect(rows[10].getAttribute('href')).toBe('/alerts');
    } finally {
      vi.useRealTimers();
    }
  });

  it('shows an empty message', async () => {
    await boot([{ key: 'security-scans', name: 'Escaneos' }]);
    await open([]);
    expect(overlay().textContent).toContain('No tienes alertas sin leer.');
  });

  it('RF-11: opening an alert marks it read and refreshes the count', async () => {
    await boot([{ key: 'security-scans', name: 'Escaneos' }], 1);
    await open([alertOf(1)]);

    const row = overlay().querySelector<HTMLAnchorElement>('a[mat-menu-item]')!;
    expect(row.getAttribute('href')).toBe('/s/runs/1?tab=ports#cert');
    row.click();
    http
      .expectOne((r) => r.method === 'PUT' && r.url === '/api/v1/alerts/a1/read')
      .flush(null, {
        status: 204,
        statusText: 'No Content',
      });
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: 0 });
  });

  it('marks all as read', async () => {
    await boot([{ key: 'security-scans', name: 'Escaneos' }], 1);
    await open([alertOf(1)]);

    [...overlay().querySelectorAll<HTMLButtonElement>('button[mat-menu-item]')]
      .find((b) => b.textContent?.includes('Marcar todas'))!
      .click();
    const request = http.expectOne('/api/v1/alerts/read-all');
    expect(request.request.body).toEqual({ state: 'unread' });
    request.flush({ marked: 1 });
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: 0 });
  });

  it('shows markup in a title as text', async () => {
    await boot([{ key: 'security-scans', name: 'Escaneos' }], 1);
    await open([alertOf(1, { title: '<img src=x onerror=alert(1)>', link: null })]);

    expect(overlay().textContent).toContain('<img src=x onerror=alert(1)>');
    expect(overlay().querySelector('img')).toBeNull();
    expect(overlay().querySelector('a[mat-menu-item]')!.getAttribute('href')).toBe('/alerts');
  });
});
