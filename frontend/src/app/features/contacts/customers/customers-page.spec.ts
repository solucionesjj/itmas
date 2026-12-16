import { OverlayContainer } from '@angular/cdk/overlay';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ApiError } from '../../../core/models/api-error';
import { NotificationService } from '../../../core/services/notification-service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ContactsApi } from '../data/contacts-api';
import { customerOf, pageOf } from '../data/contacts-fixtures';
import { CustomerNameDialog } from './customer-name-dialog';
import { CustomersPage } from './customers-page';

describe('CustomersPage (SPEC-0013 RF-14)', () => {
  const api = { searchCustomers: vi.fn(), deleteCustomer: vi.fn() };
  const dialog = { open: vi.fn() };
  const notifications = { info: vi.fn(), error: vi.fn() };
  const acme = customerOf({ name: 'Acme', contactCount: 5 });

  beforeEach(() => {
    api.searchCustomers.mockReset().mockReturnValue(of(pageOf([acme])));
    api.deleteCustomer.mockReset().mockReturnValue(of(undefined));
    dialog.open.mockReset().mockReturnValue({ afterClosed: () => of(true) });
    notifications.info.mockReset();
    notifications.error.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ContactsApi, useValue: api },
        { provide: MatDialog, useValue: dialog },
        { provide: NotificationService, useValue: notifications },
      ],
    });
  });

  const settle = async (fixture: ComponentFixture<unknown>, wait = 0) => {
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, wait));
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const render = async () => {
    const fixture = TestBed.createComponent(CustomersPage);
    await settle(fixture);
    return {
      fixture,
      page: fixture.componentInstance,
      element: fixture.nativeElement as HTMLElement,
    };
  };

  const text = (element: Element) => element.textContent!.replace(/\s+/g, ' ').trim();

  it('lists the customers with how many contacts they have, and searches', async () => {
    const { fixture, element } = await render();
    const cells = [...element.querySelectorAll('tr.mat-mdc-row td')].map(text);
    expect(cells.slice(0, 2)).toEqual(['Acme', '5']);

    const search = element.querySelector<HTMLInputElement>('input[type="search"]')!;
    search.value = ' ac ';
    search.dispatchEvent(new Event('input'));
    await settle(fixture, 350);

    expect(api.searchCustomers).toHaveBeenLastCalledWith({ search: 'ac', page: 1, pageSize: 20 });
  });

  it('creates and renames with the dialog, and reloads', async () => {
    const { page } = await render();

    dialog.open.mockReturnValue({ afterClosed: () => of(customerOf({ id: 'k5' })) });
    page['create']();
    expect(dialog.open).toHaveBeenLastCalledWith(CustomerNameDialog, { data: { customer: null } });
    expect(notifications.info).toHaveBeenLastCalledWith('Cliente creado.');
    expect(api.searchCustomers).toHaveBeenCalledTimes(2);

    dialog.open.mockReturnValue({ afterClosed: () => of(acme) });
    page['rename'](acme);
    expect(dialog.open).toHaveBeenLastCalledWith(CustomerNameDialog, { data: { customer: acme } });
    expect(notifications.info).toHaveBeenLastCalledWith('Cliente renombrado.');

    // The answer is another customer: they were merged.
    dialog.open.mockReturnValue({
      afterClosed: () => of(customerOf({ id: 'k2', name: 'ACME SAS' })),
    });
    page['rename'](acme);
    expect(notifications.info).toHaveBeenLastCalledWith('Los clientes se unieron en «ACME SAS».');
  });

  it.each([
    ['Renombrar o unir', CustomerNameDialog],
    ['Eliminar', ConfirmDialog],
  ])('the menu of a customer offers: %s', async (label, component) => {
    const { fixture, element } = await render();
    dialog.open.mockReturnValue({ afterClosed: () => of(undefined) });

    element.querySelector<HTMLElement>(`[aria-label="Más acciones de ${acme.name}"]`)!.click();
    await settle(fixture);
    const items = TestBed.inject(OverlayContainer)
      .getContainerElement()
      .querySelectorAll<HTMLElement>('[mat-menu-item]');
    [...items].find((item) => text(item.querySelector('span')!) === label)!.click();

    expect(dialog.open.mock.calls.map(([opened]) => opened)).toEqual([component]);
  });

  it('deletes after asking', async () => {
    const { page } = await render();
    dialog.open.mockReturnValue({ afterClosed: () => of(false) });
    page['delete'](acme);
    expect(dialog.open.mock.lastCall![0]).toBe(ConfirmDialog);
    expect(api.deleteCustomer).not.toHaveBeenCalled();

    dialog.open.mockReturnValue({ afterClosed: () => of(true) });
    page['delete'](acme);
    expect(api.deleteCustomer).toHaveBeenCalledWith('k1');
    expect(notifications.info).toHaveBeenCalledWith('Cliente eliminado.');
  });

  it('CA-12: shows why a customer with contacts is not deleted', async () => {
    const message = 'El cliente tiene 5 contactos. Elimínalos o pásalos a otro cliente antes.';
    api.deleteCustomer.mockReturnValue(throwError(() => new ApiError(409, { detail: message })));
    const { page } = await render();

    page['delete'](acme);

    expect(notifications.error).toHaveBeenCalledWith(message);
    expect(notifications.info).not.toHaveBeenCalled();
  });

  it('distinguishes an empty list, a search without results and an error', async () => {
    api.searchCustomers.mockReturnValue(of(pageOf([])));
    const { fixture, page, element } = await render();
    expect(text(element)).toContain('Aún no hay clientes.');

    page['search'].set('x');
    await settle(fixture);
    expect(text(element)).toContain('Ningún cliente coincide con la búsqueda.');

    api.searchCustomers.mockReturnValue(throwError(() => new Error('down')));
    page['search'].set('y');
    await settle(fixture);
    expect(text(element.querySelector('[role="alert"]')!)).toContain('Reintentar');
  });
});
