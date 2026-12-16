import { OverlayContainer } from '@angular/cdk/overlay';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { ApiError } from '../../../core/models/api-error';
import { ContactsApi } from '../data/contacts-api';
import { customerOf, pageOf } from '../data/contacts-fixtures';
import { CustomerField } from './customer-field';

describe('CustomerField (SPEC-0013 RF-11, §11)', () => {
  const api = { searchCustomers: vi.fn(), createCustomer: vi.fn() };
  const acme = customerOf({ id: 'k1', name: 'ACME S.A.S.' });
  const other = customerOf({ id: 'k2', name: 'Otra' });

  beforeEach(() => {
    api.searchCustomers.mockReset().mockReturnValue(of(pageOf([acme, other])));
    api.createCustomer.mockReset();
    TestBed.configureTestingModule({ providers: [{ provide: ContactsApi, useValue: api }] });
  });

  const settle = async (fixture: ComponentFixture<CustomerField>, wait = 0) => {
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, wait));
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const render = async (inputs: Record<string, unknown> = {}) => {
    const fixture = TestBed.createComponent(CustomerField);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await settle(fixture);
    const input = (fixture.nativeElement as HTMLElement).querySelector('input')!;
    return { fixture, input };
  };

  const type = async (
    fixture: ComponentFixture<CustomerField>,
    input: HTMLInputElement,
    text: string,
  ) => {
    input.dispatchEvent(new Event('focusin'));
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await settle(fixture, 350);
  };

  const options = () => [
    ...TestBed.inject(OverlayContainer)
      .getContainerElement()
      .querySelectorAll<HTMLElement>('mat-option'),
  ];
  const texts = () => options().map((option) => option.textContent?.replace(/\s+/g, ' ').trim());

  it('searches in the server 300 ms after the last key and asks for 20', async () => {
    const { fixture, input } = await render();
    api.searchCustomers.mockClear();

    input.value = 'a';
    input.dispatchEvent(new Event('input'));
    input.value = 'acm';
    input.dispatchEvent(new Event('input'));
    await settle(fixture, 350);

    expect(api.searchCustomers.mock.calls).toEqual([[{ search: 'acm', page: 1, pageSize: 20 }]]);
  });

  it('tells that the customers could not be searched', async () => {
    api.searchCustomers.mockReturnValue(throwError(() => new Error('down')));
    const { fixture, input } = await render({ allowCreate: true });

    await type(fixture, input, 'acm');

    expect(texts()).toEqual(['No se pudieron buscar los clientes. Inténtalo de nuevo.']);
  });

  it('chooses a customer, and typing again leaves it without one', async () => {
    const { fixture, input } = await render();
    await type(fixture, input, 'acm');
    options()[0].click();
    await settle(fixture);

    expect(fixture.componentInstance.customer()).toEqual(acme);
    expect(input.value).toBe('ACME S.A.S.');

    await type(fixture, input, 'ACME S.');
    expect(fixture.componentInstance.customer()).toBeNull();
  });

  it('shows the customer it is given and is emptied from outside', async () => {
    const { fixture, input } = await render({ customer: acme });
    expect(input.value).toBe('ACME S.A.S.');

    fixture.componentRef.setInput('customer', null);
    await settle(fixture);
    expect(input.value).toBe('');
  });

  it('can be emptied with its button', async () => {
    const { fixture, input } = await render({ customer: acme });

    (fixture.nativeElement as HTMLElement)
      .querySelector<HTMLButtonElement>('button[aria-label="Quitar el cliente"]')!
      .click();
    await settle(fixture);

    expect([input.value, fixture.componentInstance.customer()]).toEqual(['', null]);
  });

  it('takes a name written in full when leaving the field, and forgets one that is not chosen', async () => {
    const { fixture, input } = await render();
    await type(fixture, input, 'acme sas');
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', keyCode: 9, bubbles: true }));
    input.dispatchEvent(new Event('blur'));
    await settle(fixture);
    expect(fixture.componentInstance.customer()).toEqual(acme);

    await type(fixture, input, 'acm');
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', keyCode: 9, bubbles: true }));
    input.dispatchEvent(new Event('blur'));
    await settle(fixture);
    expect([input.value, fixture.componentInstance.customer()]).toEqual(['', null]);
  });

  it('warns when there are more customers than the ones it shows', async () => {
    api.searchCustomers.mockReturnValue(of(pageOf([acme], 35)));
    const { fixture, input } = await render();

    await type(fixture, input, 'a');

    expect(texts().at(-1)).toBe('Hay más clientes. Sigue escribiendo para encontrarlos.');
  });

  it('only offers to create when it is allowed and the name does not exist', async () => {
    const { fixture, input } = await render();
    await type(fixture, input, 'Nuevo');
    expect(texts()).toEqual(['ACME S.A.S.', 'Otra']);

    fixture.componentRef.setInput('allowCreate', true);
    await type(fixture, input, 'Nuevo SA');
    expect(texts().at(-1)).toBe('Crear el cliente «Nuevo SA»');

    await type(fixture, input, 'acme, sas');
    expect(texts()).toEqual(['ACME S.A.S.', 'Otra']);
  });

  it('RF-11: creates the customer and chooses it', async () => {
    const created = customerOf({ id: 'k9', name: 'Nuevo SA', contactCount: 0 });
    api.createCustomer.mockReturnValue(of(created));
    const { fixture, input } = await render({ allowCreate: true });
    await type(fixture, input, ' Nuevo SA ');

    options().at(-1)!.click();
    await settle(fixture);

    expect(api.createCustomer).toHaveBeenCalledWith('Nuevo SA');
    expect(fixture.componentInstance.customer()).toEqual(created);
    expect(input.value).toBe('Nuevo SA');
  });

  it('chooses the customer that already had that name when somebody creates it first', async () => {
    api.createCustomer.mockReturnValue(throwError(() => new ApiError(409, null)));
    const { fixture, input } = await render({ allowCreate: true });
    await type(fixture, input, 'Nuevo SA');
    const existing = customerOf({ id: 'k9', name: 'NUEVO S.A.' });
    api.searchCustomers.mockReturnValue(of(pageOf([existing])));

    options().at(-1)!.click();
    await settle(fixture);

    expect(api.searchCustomers).toHaveBeenLastCalledWith({
      name: 'Nuevo SA',
      page: 1,
      pageSize: 1,
    });
    expect(fixture.componentInstance.customer()).toEqual(existing);
  });

  it('shows why a customer could not be created', async () => {
    api.createCustomer.mockReturnValue(
      throwError(() => new ApiError(422, { detail: 'El nombre del cliente no es válido.' })),
    );
    const { fixture, input } = await render({ allowCreate: true, required: true });
    await type(fixture, input, '---');

    options().at(-1)!.click();
    await settle(fixture);

    expect(
      (fixture.nativeElement as HTMLElement).querySelector('mat-error')?.textContent,
    ).toContain('El nombre del cliente no es válido.');
    expect(fixture.componentInstance.customer()).toBeNull();
  });

  it('asks for a customer when it is required', async () => {
    const { fixture } = await render({ required: true });

    expect(fixture.componentInstance.validate()).toBe(false);
    await settle(fixture);

    expect(
      (fixture.nativeElement as HTMLElement).querySelector('mat-error')?.textContent,
    ).toContain('Elige un cliente de la lista.');
  });
});
