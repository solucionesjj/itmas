import { OverlayContainer } from '@angular/cdk/overlay';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { Subject, of, throwError } from 'rxjs';
import { ApiError } from '../../../core/models/api-error';
import { CustomerField } from '../components/customer-field';
import { ContactsApi } from '../data/contacts-api';
import { contactOf, customerOf, pageOf } from '../data/contacts-fixtures';
import { ContactFormData, ContactFormDialog } from './contact-form-dialog';

describe('ContactFormDialog (SPEC-0013 RF-11, RF-12)', () => {
  const api = {
    searchCustomers: vi.fn(),
    createCustomer: vi.fn(),
    listAreas: vi.fn(),
    createContact: vi.fn(),
    updateContact: vi.fn(),
  };
  const close = vi.fn();
  const dialogRef = { close, disableClose: false };

  beforeEach(() => {
    Object.values(api).forEach((method) => method.mockReset());
    close.mockReset();
    api.searchCustomers.mockReturnValue(of(pageOf([customerOf()])));
    api.listAreas.mockReturnValue(
      of({
        items: [
          { name: 'Infraestructura', count: 3 },
          { name: 'Operación', count: 1 },
        ],
        withoutArea: 0,
      }),
    );
    api.createContact.mockReturnValue(of(contactOf()));
    api.updateContact.mockReturnValue(of(contactOf()));
  });

  const settle = async (fixture: ComponentFixture<unknown>, wait = 0) => {
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, wait));
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const render = async (data: Partial<ContactFormData> = {}) => {
    TestBed.configureTestingModule({
      providers: [
        { provide: ContactsApi, useValue: api },
        { provide: MatDialogRef, useValue: dialogRef },
        {
          provide: MAT_DIALOG_DATA,
          useValue: { contact: null, etag: '', customer: null, ...data },
        },
      ],
    });
    const fixture = TestBed.createComponent(ContactFormDialog);
    await settle(fixture);
    const element = fixture.nativeElement as HTMLElement;
    const write = (name: string, value: string) => {
      const field = element.querySelector<HTMLInputElement>(`[formcontrolname="${name}"]`)!;
      field.value = value;
      field.dispatchEvent(new Event('input'));
    };
    const save = async () => {
      element.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
      await settle(fixture);
    };
    const field = fixture.debugElement.query(By.directive(CustomerField))
      .componentInstance as CustomerField;
    return { fixture, element, write, save, field };
  };

  const errors = (element: HTMLElement) =>
    [...element.querySelectorAll('mat-error, [role="alert"]')].map((node) =>
      node.textContent?.trim(),
    );

  it('CA-7: only the customer and the name are required', async () => {
    const { fixture, element, write, save, field } = await render();

    await save();
    expect(errors(element)).toEqual(['Elige un cliente de la lista.', 'El nombre es obligatorio.']);
    expect(api.createContact).not.toHaveBeenCalled();

    field.customer.set(customerOf());
    write('name', '  Ana Ruiz ');
    await settle(fixture);
    await save();

    expect(api.createContact).toHaveBeenCalledWith({
      customerId: 'k1',
      name: 'Ana Ruiz',
      position: null,
      area: null,
      email: null,
      primaryPhone: null,
      secondaryPhone: null,
      whatsApp: null,
      notes: null,
    });
    expect(close).toHaveBeenCalledWith(contactOf());
  });

  it('sends the nine data', async () => {
    const { write, save } = await render({ customer: customerOf() });
    write('name', 'Ana');
    write('position', 'Jefa');
    write('area', 'Redes');
    write('email', 'ana@a.example');
    write('primaryPhone', '+57 300 000 0001');
    write('secondaryPhone', '601 22');
    write('whatsApp', '@ana');
    write('notes', 'Turno\nde noche');

    await save();

    expect(api.createContact).toHaveBeenCalledWith({
      customerId: 'k1',
      name: 'Ana',
      position: 'Jefa',
      area: 'Redes',
      email: 'ana@a.example',
      primaryPhone: '+57 300 000 0001',
      secondaryPhone: '601 22',
      whatsApp: '@ana',
      notes: 'Turno\nde noche',
    });
  });

  it('RF-11: creates the customer from the form', async () => {
    const created = customerOf({ id: 'k9', name: 'Nuevo' });
    api.createCustomer.mockReturnValue(of(created));
    const { fixture, element, write, save } = await render();
    const input = element.querySelector<HTMLInputElement>('app-customer-field input')!;
    input.dispatchEvent(new Event('focusin'));
    input.value = 'Nuevo';
    input.dispatchEvent(new Event('input'));
    await settle(fixture, 350);

    [
      ...TestBed.inject(OverlayContainer)
        .getContainerElement()
        .querySelectorAll<HTMLElement>('mat-option'),
    ]
      .at(-1)!
      .click();
    await settle(fixture);
    write('name', 'Ana');
    await save();

    expect(api.createContact.mock.lastCall![0].customerId).toBe('k9');
  });

  it('CA-11: shows the conflict when somebody else changed the contact, and keeps what was written', async () => {
    const message = 'Otra persona modificó este contacto. Recarga los datos e inténtalo de nuevo.';
    api.updateContact.mockReturnValue(throwError(() => new ApiError(412, { detail: message })));
    const { element, write, save } = await render({ contact: contactOf(), etag: '"3"' });
    write('position', 'Directora');

    await save();

    expect(api.updateContact.mock.lastCall!.slice(0, 2)).toEqual(['c1', '"3"']);
    expect(errors(element)).toEqual([message]);
    expect(close).not.toHaveBeenCalled();
    expect(element.querySelector<HTMLInputElement>('[formcontrolname="position"]')!.value).toBe(
      'Directora',
    );
    expect(element.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
  });

  it('cannot be closed while it saves, and can after an error', async () => {
    const answer = new Subject<never>();
    api.createContact.mockReturnValue(answer);
    const { fixture, write, save } = await render({ customer: customerOf() });
    write('name', 'Ana');

    await save();
    expect(dialogRef.disableClose).toBe(true);

    answer.error(new Error('down'));
    await settle(fixture);
    expect(dialogRef.disableClose).toBe(false);
  });

  it('opens with the data of the contact to edit', async () => {
    const { element, save } = await render({
      contact: contactOf({ notes: 'Nota', whatsApp: '@ana' }),
      etag: '"1"',
    });

    expect(element.querySelector('h2')!.textContent).toContain('Editar contacto');
    expect(element.querySelector<HTMLInputElement>('app-customer-field input')!.value).toBe(
      'Cliente A',
    );
    await save();
    expect(api.updateContact.mock.lastCall![2]).toEqual({
      customerId: 'k1',
      name: 'Ana Ruiz',
      position: 'Jefa de TI',
      area: 'Infraestructura',
      email: 'ana@a.example',
      primaryPhone: '300 000 0001',
      secondaryPhone: null,
      whatsApp: '@ana',
      notes: 'Nota',
    });
  });

  it('RF-12: suggests the existing areas, whatever the accents', async () => {
    const { fixture, element, write } = await render();
    expect(api.listAreas).toHaveBeenCalledWith();

    element
      .querySelector<HTMLInputElement>('[formcontrolname="area"]')!
      .dispatchEvent(new Event('focusin'));
    write('area', 'operacion');
    await settle(fixture);

    const options = TestBed.inject(OverlayContainer)
      .getContainerElement()
      .querySelectorAll('mat-option');
    expect([...options].map((option) => option.textContent?.trim())).toEqual(['Operación']);
  });

  it('asks for the country code and not to write passwords', async () => {
    const { element } = await render();

    expect(element.textContent).toContain(
      'Incluye el indicativo del país, por ejemplo +57 300 000 0001.',
    );
    expect(element.textContent).toContain('No escribas contraseñas ni datos sensibles.');
  });
});
