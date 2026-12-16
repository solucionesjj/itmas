import { BreakpointObserver } from '@angular/cdk/layout';
import { OverlayContainer } from '@angular/cdk/overlay';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../../auth/services/auth-service';
import { ApiError } from '../../../core/models/api-error';
import { NotificationService } from '../../../core/services/notification-service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { CustomerField } from '../components/customer-field';
import { ContactsApi } from '../data/contacts-api';
import { contactOf, customerOf, pageOf } from '../data/contacts-fixtures';
import { Contact, ContactAreas } from '../data/contacts.models';
import { By } from '@angular/platform-browser';
import { ContactDetailDialog } from './contact-detail-dialog';
import { ContactFormDialog } from './contact-form-dialog';
import { ContactsPage } from './contacts-page';

describe('ContactsPage (SPEC-0013 §8.1)', () => {
  let permissions: string[];
  let narrow: boolean;
  const api = {
    searchContacts: vi.fn(),
    listAreas: vi.fn(),
    searchCustomers: vi.fn(),
    getContact: vi.fn(),
    deleteContact: vi.fn(),
  };
  const notifications = { info: vi.fn(), error: vi.fn() };
  const dialog = { open: vi.fn() };

  const areas = (names: string[], withoutArea = 0): ContactAreas => ({
    items: names.map((name) => ({ name, count: 1 })),
    withoutArea,
  });

  beforeEach(() => {
    permissions = ['contacts.read'];
    narrow = false;
    api.searchContacts.mockReset().mockReturnValue(of(pageOf([contactOf()])));
    api.listAreas.mockReset().mockReturnValue(of(areas(['Infraestructura', 'Redes'], 2)));
    api.searchCustomers.mockReset().mockReturnValue(of(pageOf([customerOf()])));
    api.getContact.mockReset();
    api.deleteContact.mockReset();
    notifications.info.mockReset();
    notifications.error.mockReset();
    dialog.open.mockReset().mockReturnValue({ afterClosed: () => of(undefined) });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ContactsApi, useValue: api },
        { provide: MatDialog, useValue: dialog },
        { provide: NotificationService, useValue: notifications },
        {
          provide: AuthService,
          useValue: { hasPermission: (permission: string) => permissions.includes(permission) },
        },
        {
          provide: BreakpointObserver,
          useValue: { observe: () => of({ matches: narrow, breakpoints: {} }) },
        },
      ],
    });
  });

  const settle = async (fixture: ComponentFixture<ContactsPage>, wait = 0) => {
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, wait));
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const render = async () => {
    const fixture = TestBed.createComponent(ContactsPage);
    await settle(fixture, 350); // search debounce
    return {
      fixture,
      page: fixture.componentInstance,
      element: fixture.nativeElement as HTMLElement,
    };
  };

  const text = (node: Element | null | undefined) =>
    node?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const row = (element: HTMLElement) => element.querySelector('tr.mat-mdc-row')!;
  const labels = (element: Element) =>
    [...element.querySelectorAll('[aria-label]')].map((node) => node.getAttribute('aria-label'));
  const lastQuery = () => api.searchContacts.mock.lastCall![0];
  const choose = async (fixture: ComponentFixture<ContactsPage>, customer: unknown) => {
    (
      fixture.debugElement.query(By.directive(CustomerField)).componentInstance as CustomerField
    ).customer.set(customer as never);
    await settle(fixture, 350);
  };
  /** The open menu or list, which is shown over the page. */
  const overlay = () => TestBed.inject(OverlayContainer).getContainerElement();
  const options = () => [...overlay().querySelectorAll<HTMLElement>('mat-option')];
  /** Opens a select of the filters as a person does, by its label. */
  const openSelect = async (fixture: ComponentFixture<ContactsPage>, label: string) => {
    const field = [
      ...(fixture.nativeElement as HTMLElement).querySelectorAll('mat-form-field'),
    ].find((item) => text(item.querySelector('mat-label')) === label)!;
    field.querySelector<HTMLElement>('.mat-mdc-select-trigger')!.click();
    await settle(fixture);
  };
  const pick = async (fixture: ComponentFixture<ContactsPage>, label: string) => {
    options()
      .find((option) => text(option) === label)!
      .click();
    await settle(fixture);
  };
  const button = (element: HTMLElement, label: string) =>
    [...element.querySelectorAll('button')].find((item) => text(item).includes(label));

  it('RF-1: lists the contacts ordered by customer and name', async () => {
    const { element } = await render();

    expect(lastQuery()).toEqual({
      search: '',
      customerId: '',
      area: '',
      withoutArea: false,
      sort: 'customer',
      descending: false,
      page: 1,
      pageSize: 20,
    });
    const cells = [...row(element).querySelectorAll('td')].map(text);
    expect(cells.slice(0, 4)).toEqual(['Cliente A', 'Ana Ruiz', 'Jefa de TI', 'Infraestructura']);
    expect(cells[4]).toContain('300 000 0001');
    expect(cells[5]).toContain('ana@a.example');
  });

  it('RNF-3, RF-9: copies and calls from the row, naming the person', async () => {
    const { element } = await render();

    expect(labels(row(element))).toEqual([
      'Copiar el teléfono de Ana Ruiz',
      'Llamar a Ana Ruiz',
      'Copiar el correo de Ana Ruiz',
    ]);
  });

  it('CA-6: shows no button without its datum, and the secondary phone when there is no primary', async () => {
    const without: Partial<Contact> = { email: null, primaryPhone: null };
    api.searchContacts.mockReturnValue(
      of(
        pageOf([
          contactOf(without),
          contactOf({ ...without, id: 'c2', secondaryPhone: { number: '601 22', dial: '60122' } }),
        ]),
      ),
    );
    const { element } = await render();

    const [none, secondary] = [...element.querySelectorAll('tr.mat-mdc-row')];
    expect(none.querySelectorAll('td a, td [aria-label]')).toHaveLength(0);
    expect(secondary.querySelector('a')!.getAttribute('href')).toBe('tel:60122');
    expect(secondary.textContent).toContain('601 22');
  });

  it('RF-5: the row and the name open the detail, and copying or calling does not', async () => {
    const { element } = await render();

    row(element).querySelector<HTMLElement>('td')!.click();
    button(element, 'Ana Ruiz')!.click();
    expect(dialog.open).toHaveBeenCalledTimes(2);
    expect(dialog.open.mock.lastCall![0]).toBe(ContactDetailDialog);
    expect(dialog.open.mock.lastCall![1].data.contact).toEqual(contactOf());

    element.querySelector<HTMLElement>('button[aria-label^="Copiar el correo"]')!.click();
    const call = element.querySelector<HTMLElement>('a[href^="tel:"]')!;
    call.addEventListener('click', (event) => event.preventDefault());
    call.click();
    expect(dialog.open).toHaveBeenCalledTimes(2);
  });

  it('RF-2: filters by text, customer and area together', async () => {
    const { fixture, page, element } = await render();

    const search = element.querySelector<HTMLInputElement>('input[type="search"]')!;
    search.value = ' ana ';
    search.dispatchEvent(new Event('input'));
    page['onArea']('Redes');
    await choose(fixture, customerOf());

    expect(lastQuery()).toMatchObject({
      search: 'ana',
      customerId: 'k1',
      area: 'Redes',
      withoutArea: false,
      page: 1,
    });
  });

  it('CA-3: changing the customer reloads the areas and drops the one it does not have', async () => {
    const { fixture, page } = await render();
    expect(api.listAreas).toHaveBeenLastCalledWith(undefined);
    page['onArea']('Redes');
    await settle(fixture);
    expect(lastQuery().area).toBe('Redes');

    api.listAreas.mockReturnValue(of(areas(['Infraestructura'])));
    await choose(fixture, customerOf());

    expect(api.listAreas).toHaveBeenLastCalledWith('k1');
    expect(page['area']()).toBe('');
    expect(lastQuery()).toMatchObject({ customerId: 'k1', area: '' });
  });

  it('CA-3: keeps the area that the new customer also has', async () => {
    const { fixture, page } = await render();
    page['onArea']('Redes');

    api.listAreas.mockReturnValue(of(areas(['Redes'])));
    await choose(fixture, customerOf());

    expect(lastQuery()).toMatchObject({ customerId: 'k1', area: 'Redes' });
  });

  it('CA-3, CA-24: chooses the area in its list, which only offers "Sin área" when somebody has none', async () => {
    const { fixture } = await render();

    await openSelect(fixture, 'Área');
    expect(options().map(text)).toEqual(['Todas', 'Infraestructura', 'Redes', 'Sin área']);
    await pick(fixture, 'Redes');
    expect(lastQuery()).toMatchObject({ area: 'Redes', withoutArea: false });

    await openSelect(fixture, 'Área');
    await pick(fixture, 'Sin área');
    expect(lastQuery()).toMatchObject({ area: '', withoutArea: true });

    api.listAreas.mockReturnValue(of(areas(['Redes'], 0)));
    await choose(fixture, customerOf());
    expect(lastQuery()).toMatchObject({ area: '', withoutArea: false });
    await openSelect(fixture, 'Área');
    expect(options().map(text)).toEqual(['Todas', 'Redes']);
  });

  it('RF-1: the headers order the list and the paginator changes the page', async () => {
    api.searchContacts.mockReturnValue(of({ ...pageOf([contactOf()]), total: 45 }));
    const { fixture, element } = await render();

    const header = [...element.querySelectorAll<HTMLElement>('th')].find(
      (item) => text(item) === 'Área',
    )!;
    header.querySelector<HTMLElement>('[role="button"]')!.click();
    await settle(fixture);
    expect(lastQuery()).toMatchObject({ sort: 'area', descending: false, page: 1 });

    element.querySelector<HTMLElement>('.mat-mdc-paginator-navigation-next')!.click();
    await settle(fixture);
    expect(lastQuery()).toMatchObject({ sort: 'area', page: 2 });
  });

  it('RF-12, RF-13: the menu of a contact edits and deletes it', async () => {
    permissions.push('contacts.manage');
    api.getContact.mockReturnValue(of({ value: contactOf(), etag: '"1"' }));
    const { fixture, element } = await render();
    const pickAction = async (label: string) => {
      element.querySelector<HTMLElement>('[aria-label="Más acciones de Ana Ruiz"]')!.click();
      await settle(fixture);
      [...overlay().querySelectorAll<HTMLElement>('[mat-menu-item]')]
        .find((item) => text(item.querySelector('span')) === label)!
        .click();
      await settle(fixture);
    };

    await pickAction('Editar');
    expect(dialog.open.mock.calls.map(([component]) => component)).toEqual([ContactFormDialog]);

    await pickAction('Eliminar');
    expect(dialog.open.mock.calls.map(([component]) => component)).toEqual([
      ContactFormDialog,
      ConfirmDialog,
    ]);
  });

  it('RF-1: orders by area and goes back to the customer without a direction', async () => {
    const { fixture, page } = await render();

    page['onSort']({ active: 'area', direction: 'desc' });
    await settle(fixture);
    expect(lastQuery()).toMatchObject({ sort: 'area', descending: true });

    page['onSort']({ active: 'area', direction: '' });
    await settle(fixture);
    expect(lastQuery()).toMatchObject({ sort: 'customer', descending: false });
  });

  it('CA-20: hides the management without contacts.manage', async () => {
    const { element } = await render();

    expect(labels(element).filter((label) => label?.startsWith('Más acciones'))).toEqual([]);
    expect(text(element)).not.toContain('Nuevo contacto');
    expect(text(element)).not.toContain('Importar');
  });

  it('RF-16: offers to import to who can manage', async () => {
    permissions.push('contacts.manage');
    const { element } = await render();

    expect(element.querySelector('a[href="/contacts/import"]')?.textContent).toContain(
      'Importar Excel',
    );
  });

  it('creates with the filtered customer already chosen', async () => {
    permissions.push('contacts.manage');
    const { fixture, element } = await render();
    await choose(fixture, customerOf());
    api.searchContacts.mockClear();
    dialog.open.mockReturnValue({ afterClosed: () => of(contactOf()) });

    button(element, 'Nuevo contacto')!.click();

    expect(dialog.open).toHaveBeenLastCalledWith(ContactFormDialog, {
      data: { contact: null, etag: '', customer: customerOf() },
    });
    expect(notifications.info).toHaveBeenCalledWith('Contacto creado.');
    expect(api.searchContacts).toHaveBeenCalledTimes(1);
  });

  it('edits with the version it reads at that moment', async () => {
    permissions.push('contacts.manage');
    const fresh = contactOf({ position: 'Directora', revision: 4 });
    api.getContact.mockReturnValue(of({ value: fresh, etag: '"4"' }));
    const { element, page } = await render();
    expect(labels(element)).toContain('Más acciones de Ana Ruiz');
    dialog.open.mockReturnValue({ afterClosed: () => of(fresh) });

    page['edit'](contactOf());

    expect(dialog.open).toHaveBeenLastCalledWith(ContactFormDialog, {
      data: { contact: fresh, etag: '"4"', customer: null },
    });
    expect(notifications.info).toHaveBeenCalledWith('Contacto actualizado.');
  });

  it('tells that the contact to edit is no longer there, and reloads', async () => {
    permissions.push('contacts.manage');
    api.getContact.mockReturnValue(throwError(() => new ApiError(404, null)));
    const { page } = await render();
    api.searchContacts.mockClear();

    page['edit'](contactOf());

    expect(notifications.error).toHaveBeenCalledWith('El contacto ya no existe.');
    expect(api.searchContacts).toHaveBeenCalledTimes(1);
  });

  it('RF-13: deleting a contact asks first', async () => {
    permissions.push('contacts.manage');
    api.deleteContact.mockReturnValue(of(undefined));
    const { page } = await render();

    dialog.open.mockReturnValue({ afterClosed: () => of(false) });
    page['delete'](contactOf());
    expect(dialog.open.mock.lastCall![1].data.message).toBe(
      'Se eliminará a Ana Ruiz de Cliente A. No se puede deshacer.',
    );
    expect(api.deleteContact).not.toHaveBeenCalled();

    dialog.open.mockReturnValue({ afterClosed: () => of(true) });
    page['delete'](contactOf());
    expect(api.deleteContact).toHaveBeenCalledWith('c1');
    expect(notifications.info).toHaveBeenCalledWith('Contacto eliminado.');
  });

  it('goes back to the last page when the one it shows is left empty', async () => {
    permissions.push('contacts.manage');
    const { fixture, page } = await render();
    api.searchContacts.mockImplementation((query: { page: number }) =>
      of({ ...pageOf(query.page === 2 ? [] : [contactOf()]), total: 20 }),
    );

    page['onPage']({ pageIndex: 1, pageSize: 20, length: 21 });
    await settle(fixture);

    expect(lastQuery().page).toBe(1);
  });

  it('RF-2: keeps what is being written, with its spaces, and empties it with the filters', async () => {
    const { fixture, element } = await render();
    const search = element.querySelector<HTMLInputElement>('input[type="search"]')!;
    const write = async (value: string) => {
      search.value = value;
      search.dispatchEvent(new Event('input'));
      await settle(fixture, 350);
    };

    await write('ana ');
    expect(lastQuery().search).toBe('ana');
    expect(search.value).toBe('ana ');
    await write('ana ruiz');
    expect(lastQuery().search).toBe('ana ruiz');

    button(element, 'Limpiar filtros')!.click();
    await settle(fixture, 350);
    expect(search.value).toBe('');
  });

  it('RF-1: shows the order of the data also after an error', async () => {
    const { fixture, page, element } = await render();
    page['onSort']({ active: 'area', direction: 'desc' });
    api.searchContacts.mockReturnValueOnce(throwError(() => new Error('down')));
    page['retry']();
    await settle(fixture);
    page['retry']();
    await settle(fixture);

    const sorted = [...element.querySelectorAll('th[aria-sort]')]
      .filter((header) => header.getAttribute('aria-sort') !== 'none')
      .map((header) => [text(header), header.getAttribute('aria-sort')]);
    expect(sorted).toEqual([['Área', 'descending']]);
  });

  it('RF-1: can also be ordered in a narrow screen', async () => {
    narrow = true;
    const { fixture } = await render();

    await openSelect(fixture, 'Ordenar por');
    await pick(fixture, 'Área');

    expect(lastQuery()).toMatchObject({ sort: 'area', descending: false });
  });

  it('RN-5: follows the area when its spelling is corrected, and not another one', async () => {
    api.listAreas.mockReturnValue(of(areas(['Operacion', 'T.I.'])));
    const { fixture, page } = await render();

    page['onArea']('Operacion');
    api.listAreas.mockReturnValue(of(areas(['Operación', 'TI'])));
    page['retry']();
    await settle(fixture);
    expect(lastQuery().area).toBe('Operación');

    page['onArea']('T.I.');
    page['retry']();
    await settle(fixture);
    expect(lastQuery().area).toBe('');
  });

  it('distinguishes an empty directory from filters without results, and cleans the filters', async () => {
    api.searchContacts.mockReturnValue(of(pageOf([])));
    const { fixture, page, element } = await render();
    expect(text(element)).toContain('Aún no hay contactos.');
    expect(text(element)).not.toContain('Crea el primero');

    page['onArea']('Redes');
    await choose(fixture, customerOf());
    expect(text(element)).toContain('Ningún contacto coincide con los filtros.');

    button(element, 'Limpiar filtros')!.click();
    await settle(fixture, 350);
    expect(lastQuery()).toMatchObject({ search: '', customerId: '', area: '' });
    expect(element.querySelector<HTMLInputElement>('app-customer-field input')!.value).toBe('');
  });

  it('tells who can manage how to begin', async () => {
    permissions.push('contacts.manage');
    api.searchContacts.mockReturnValue(of(pageOf([])));

    expect(text((await render()).element)).toContain(
      'Aún no hay contactos. Crea el primero o impórtalos desde Excel.',
    );
  });

  it('offers to try again when the list fails', async () => {
    api.searchContacts.mockReturnValue(throwError(() => new Error('down')));
    const { fixture, element } = await render();
    expect(text(element.querySelector('[role="alert"]'))).toContain(
      'No se pudieron cargar los contactos.',
    );

    api.searchContacts.mockReturnValue(of(pageOf([contactOf()])));
    button(element, 'Reintentar')!.click();
    await settle(fixture);
    expect(text(element)).toContain('Ana Ruiz');
  });

  it('CA-22: in a narrow screen each contact is one cell with its name, customer, area and buttons', async () => {
    narrow = true;
    const { element } = await render();

    const cells = [...row(element).querySelectorAll('td')];
    expect(cells).toHaveLength(1);
    for (const datum of ['Ana Ruiz', 'Cliente A', 'Infraestructura', '300 000 0001']) {
      expect(text(cells[0])).toContain(datum);
    }
    expect(labels(cells[0])).toEqual([
      'Copiar el teléfono de Ana Ruiz',
      'Llamar a Ana Ruiz',
      'Copiar el correo de Ana Ruiz',
    ]);
  });

  it('renders the data as text, never as HTML', async () => {
    api.searchContacts.mockReturnValue(
      of(pageOf([contactOf({ name: '<img src=x onerror=alert(1)>', area: '<b>x</b>' })])),
    );

    const { element } = await render();

    expect(element.querySelector('td img, td b')).toBeNull();
    expect(text(element)).toContain('<img src=x onerror=alert(1)>');
  });
});
