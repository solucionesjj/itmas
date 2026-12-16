import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AlertItem } from '../../core/alerts/alerts.models';
import { AlertsPage } from './alerts-page';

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

const pageOf = (items: AlertItem[], total = items.length, page = 1, pageSize = 25) => ({
  items,
  page,
  pageSize,
  total,
});

describe('AlertsPage (SPEC-0012 RF-11..RF-16, §8.2, §8.3)', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<AlertsPage>;
  const el = () => fixture.nativeElement as HTMLElement;
  const overlay = () => document.querySelector('.cdk-overlay-container') as HTMLElement;
  const text = () => el().textContent ?? '';

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 's/runs/:id', component: Blank },
          { path: '**', component: Blank },
        ]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AlertsPage);
  });

  afterEach(() => {
    fixture.destroy();
    http.verify();
  });

  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const listRequest = () => http.expectOne((r) => r.method === 'GET' && r.url === '/api/v1/alerts');

  /** Starts the page: the inbox loads the sources and the page the first list. */
  const boot = async (
    items: AlertItem[] = [alertOf(1)],
    sources = [
      { key: 'security-scans', name: 'Escaneos' },
      { key: 'backups', name: 'Respaldos' },
    ],
    total = items.length,
  ) => {
    fixture.detectChanges();
    http.expectOne('/api/v1/alerts/sources').flush(sources);
    if (sources.length) http.expectOne('/api/v1/alerts/unread-count').flush({ count: 0 });
    listRequest().flush(pageOf(items, total));
    await settle();
  };

  const button = (name: string) =>
    [...el().querySelectorAll('button, a')].find((b) =>
      (b.textContent ?? '').trim().includes(name),
    ) as HTMLElement;

  const choose = async (label: string, option: string) => {
    const field = [...el().querySelectorAll('mat-form-field')].find((f) =>
      (f.textContent ?? '').includes(label),
    )!;
    (field.querySelector('.mat-mdc-select-trigger') as HTMLElement).click();
    await settle();
    const item = [...overlay().querySelectorAll('mat-option')].find(
      (o) => (o.textContent ?? '').trim() === option,
    ) as HTMLElement;
    item.click();
    await settle();
  };

  it('CA-9: filters by source, severity and state and pages', async () => {
    await boot([alertOf(1)], undefined, 60);
    // The default is "Sin leer".
    await choose('Fuente', 'Respaldos');
    let req = listRequest();
    expect(req.request.params.get('source')).toBe('backups');
    expect(req.request.params.get('state')).toBe('unread');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('25');
    req.flush(pageOf([alertOf(1)], 60));
    await settle();

    await choose('Severidad', 'Crítica');
    req = listRequest();
    expect(req.request.params.get('severity')).toBe('critical');
    expect(req.request.params.get('source')).toBe('backups');
    req.flush(pageOf([alertOf(1)], 60));
    await settle();

    button('Resueltas').click();
    await settle();
    req = listRequest();
    expect(req.request.params.get('state')).toBe('resolved');
    req.flush(pageOf([alertOf(1)], 60));
    await settle();

    (el().querySelector('.mat-mdc-paginator-navigation-next') as HTMLElement).click();
    await settle();
    req = listRequest();
    expect(req.request.params.get('page')).toBe('2');
    expect(req.request.params.get('state')).toBe('resolved');
    req.flush(pageOf([alertOf(2)], 60, 2));
    await settle();
  });

  it('CA-9: changing any filter goes back to page 1', async () => {
    await boot([alertOf(1)], undefined, 120);
    const toSecondPage = async () => {
      (el().querySelector('.mat-mdc-paginator-navigation-next') as HTMLElement).click();
      await settle();
      const req = listRequest();
      expect(req.request.params.get('page')).toBe('2');
      req.flush(pageOf([alertOf(2)], 120, 2));
      await settle();
    };
    const expectFirstPage = async (key: string, value: string) => {
      // A request the page replaced before it answered is cancelled: only the live one counts.
      const live = http
        .match((r) => r.method === 'GET' && r.url === '/api/v1/alerts')
        .filter((r) => !r.cancelled);
      expect(live.length).toBe(1);
      const req = live[0];
      expect(req.request.params.get(key)).toBe(value);
      expect(req.request.params.get('page')).toBe('1');
      req.flush(pageOf([alertOf(1)], 120));
      await settle();
    };

    await toSecondPage();
    await choose('Fuente', 'Respaldos');
    await expectFirstPage('source', 'backups');

    await toSecondPage();
    await choose('Severidad', 'Crítica');
    await expectFirstPage('severity', 'critical');

    await toSecondPage();
    button('Resueltas').click();
    await settle();
    await expectFirstPage('state', 'resolved');
  });

  it('CA-9: going back to all sources and severities sends no such filter', async () => {
    await boot();
    await choose('Fuente', 'Respaldos');
    listRequest().flush(pageOf([]));
    await settle();
    await choose('Fuente', 'Todas');
    const req = listRequest();
    expect(req.request.params.has('source')).toBe(false);
    req.flush(pageOf([]));
    await settle();
  });

  it('CA-6: mark all read sends the current filters', async () => {
    await boot();
    await choose('Severidad', 'Alta');
    listRequest().flush(pageOf([alertOf(1)]));
    await settle();

    button('Marcar todas como leídas').click();
    const post = http.expectOne('/api/v1/alerts/read-all');
    expect(post.request.body).toEqual({ state: 'unread', severity: 'high' });
    post.flush({ marked: 1 });
    // Then the page and the bell reload.
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: 0 });
    listRequest().flush(pageOf([]));
    await settle();
    expect(text()).toContain('No tienes alertas sin leer.');
  });

  it('marks one alert as read and as unread, and reloads the page and the count', async () => {
    await boot([alertOf(1), alertOf(2, { read: true })], undefined, 2);
    button('Marcar como leída').click();
    const put = http.expectOne('/api/v1/alerts/a1/read');
    expect(put.request.method).toBe('PUT');
    put.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: 0 });
    listRequest().flush(pageOf([alertOf(1, { read: true }), alertOf(2, { read: true })]));
    await settle();

    button('Marcar como no leída').click();
    const del = http.expectOne('/api/v1/alerts/a1/read');
    expect(del.request.method).toBe('DELETE');
    del.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: 1 });
    listRequest().flush(pageOf([alertOf(1)]));
    await settle();
  });

  it('reloads the list and the count when an action fails, e.g. the alert is gone (404)', async () => {
    await boot([alertOf(1)]);
    button('Marcar como leída').click();
    http
      .expectOne('/api/v1/alerts/a1/read')
      .flush({ title: 'No encontrada' }, { status: 404, statusText: 'Not Found' });
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: 0 });
    listRequest().flush(pageOf([]));
    await settle();
    expect(text()).not.toContain('Alerta 1');
  });

  it('RF-11: View marks the alert as read and opens its link with the query and fragment', async () => {
    await boot();
    const view = button('Ver') as HTMLAnchorElement;
    expect(view.getAttribute('href')).toBe('/s/runs/1?tab=ports#cert');
    view.click();
    const put = http.expectOne('/api/v1/alerts/a1/read');
    expect(put.request.method).toBe('PUT');
    // The router lands on the route with its query and fragment, not on an encoded path (Review Focus 4).
    await fixture.whenStable();
    const router = TestBed.inject(Router);
    const tree = router.parseUrl(router.url);
    expect(tree.root.children['primary'].segments.map((s) => s.path)).toEqual(['s', 'runs', '1']);
    expect(tree.queryParams).toEqual({ tab: 'ports' });
    expect(tree.fragment).toBe('cert');
    put.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: 0 });
    listRequest().flush(pageOf([]));
    await settle();
  });

  it('has no View button when the alert has no link', async () => {
    await boot([alertOf(1, { link: null })]);
    expect(button('Ver')).toBeUndefined();
  });

  it('shows severity, source, title, message and when it was last notified', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    try {
      vi.setSystemTime(new Date('2026-12-16T12:00:00Z'));
      await boot([alertOf(1, { severity: 'critical', title: 'Certificado vencido' })]);
      expect(text()).toContain('Crítica');
      expect(text()).toContain('Escaneos');
      expect(text()).toContain('Certificado vencido');
      expect(text()).toContain('Mensaje');
      expect(text()).toContain('hace 2 horas');
    } finally {
      vi.useRealTimers();
    }
  });

  it('shows how many times it was notified and when it was resolved', async () => {
    await boot(
      [
        alertOf(1, { notifyCount: 3 }),
        alertOf(2, { resolvedAt: '2026-12-17T08:00:00Z', read: true }),
      ],
      undefined,
      2,
    );
    const cards = el().querySelectorAll('li.alert');
    expect(cards[0].textContent).toContain('Avisada 3 veces · primer aviso el');
    expect(cards[0].textContent).not.toContain('Resuelta');
    expect(cards[1].textContent).toContain('Resuelta el');
    expect(cards[1].textContent).not.toContain('Avisada');
  });

  it('CA-14: a renotified alert shows "Avisada 2 veces"', async () => {
    await boot([alertOf(1, { notifyCount: 2 })]);
    expect(text()).toContain('Avisada 2 veces');
  });

  it('shows the message without sources, keeping its line breaks as text', async () => {
    await boot([alertOf(1, { message: 'Línea 1\nLínea 2' })]);
    const message = el().querySelector('.alert-message') as HTMLElement;
    expect(message.textContent).toBe('Línea 1\nLínea 2');
    expect(message.children.length).toBe(0);
  });

  it('shows markup as text', async () => {
    const markup = '<img src=x onerror=alert(1)>';
    await boot([alertOf(1, { title: markup, message: `<b>${markup}</b>` })]);
    expect(el().querySelector('li.alert img')).toBeNull();
    expect(el().querySelector('li.alert b')).toBeNull();
    expect(text()).toContain(markup);
  });

  it('says so when the person can see no source', async () => {
    await boot([], []);
    expect(text()).toContain('No tienes permiso para ver alertas de ningún módulo.');
  });

  it('does not say it before the sources arrive', async () => {
    fixture.detectChanges();
    expect(text()).not.toContain('No tienes permiso');
    http.expectOne('/api/v1/alerts/sources').flush([]);
    listRequest().flush(pageOf([]));
    await settle();
    expect(text()).toContain('No tienes permiso');
  });

  it('shows the empty messages of "Sin leer" and of the other filters', async () => {
    await boot([]);
    expect(text()).toContain('No tienes alertas sin leer.');
    button('Todas').click();
    await settle();
    listRequest().flush(pageOf([]));
    await settle();
    expect(text()).toContain('No hay alertas con estos filtros.');
  });

  it('shows an error with Reintentar that loads the list again', async () => {
    fixture.detectChanges();
    http.expectOne('/api/v1/alerts/sources').flush([{ key: 'backups', name: 'Respaldos' }]);
    http.expectOne('/api/v1/alerts/unread-count').flush({ count: 0 });
    listRequest().flush(null, { status: 500, statusText: 'Error' });
    await settle();
    expect(text()).toContain('No se pudieron cargar las alertas.');
    button('Reintentar').click();
    listRequest().flush(pageOf([alertOf(1)]));
    await settle();
    expect(text()).toContain('Alerta 1');
    expect(text()).not.toContain('No se pudieron cargar');
  });
});
