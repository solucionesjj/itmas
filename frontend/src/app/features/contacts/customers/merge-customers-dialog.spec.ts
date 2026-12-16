import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { Subject, of, throwError } from 'rxjs';
import { ApiError } from '../../../core/models/api-error';
import { ContactsApi } from '../data/contacts-api';
import { customerOf } from '../data/contacts-fixtures';
import { MergeCustomersDialog } from './merge-customers-dialog';

describe('MergeCustomersDialog (SPEC-0013 §8.2b)', () => {
  const api = { mergeCustomers: vi.fn() };
  const close = vi.fn();
  const dialogRef = { close, disableClose: false };
  const source = customerOf({ id: 'k1', name: 'Acme', contactCount: 5, revision: 2 });
  const target = customerOf({ id: 'k2', name: 'ACME S.A.S.', contactCount: 3 });

  beforeEach(() => {
    api.mergeCustomers.mockReset();
    close.mockReset();
  });

  const settle = async (fixture: ComponentFixture<unknown>) => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const render = async (movedContacts: number, conflictingContacts: string[] = []) => {
    const preview = { dryRun: true, target, movedContacts, conflictingContacts };
    TestBed.configureTestingModule({
      providers: [
        { provide: ContactsApi, useValue: api },
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { source, target, preview } },
      ],
    });
    const fixture = TestBed.createComponent(MergeCustomersDialog);
    await settle(fixture);
    return { fixture, element: fixture.nativeElement as HTMLElement };
  };

  const text = (element: HTMLElement) => element.textContent!.replace(/\s+/g, ' ');
  const buttons = (element: HTMLElement) =>
    [...element.querySelectorAll('button')].map((button) => button.textContent?.trim());

  it('CA-25: shows both names and the count, and merges only after confirming', async () => {
    api.mergeCustomers.mockReturnValue(of({}));
    const { fixture, element } = await render(5);

    expect(text(element)).toContain('Ya existe el cliente «ACME S.A.S.»');
    expect(text(element)).toContain(
      'Los 5 contactos de «Acme» pasarán a «ACME S.A.S.» y «Acme» se eliminará. No se puede deshacer.',
    );
    expect(buttons(element)).toEqual(['Cancelar', 'Unir clientes']);
    expect(api.mergeCustomers).not.toHaveBeenCalled();

    element.querySelectorAll('button')[1].click();
    await settle(fixture);

    expect(api.mergeCustomers.mock.calls).toEqual([['k1', '"2"', 'k2', false]]);
    expect(close).toHaveBeenCalledWith(true);
  });

  it.each([
    [1, 'El contacto de «Acme» pasará a «ACME S.A.S.» y «Acme» se eliminará.'],
    [0, '«Acme» no tiene contactos y se eliminará.'],
  ])('writes well %i contacts', async (count, expected) => {
    expect(text((await render(count)).element)).toContain(expected);
  });

  it('CA-26: lists the shared contacts and does not offer to merge', async () => {
    const { element } = await render(5, ['Ana Ruiz', 'Luis Mora']);

    expect([...element.querySelectorAll('li')].map((item) => item.textContent?.trim())).toEqual([
      'Ana Ruiz',
      'Luis Mora',
    ]);
    expect(text(element)).toContain('Elimina o cambia el nombre de uno de cada pareja');
    expect(buttons(element)).toEqual(['Cerrar']);
  });

  it('cannot be closed while it merges', async () => {
    api.mergeCustomers.mockReturnValue(new Subject());
    const { fixture, element } = await render(5);

    element.querySelectorAll('button')[1].click();
    await settle(fixture);

    expect(dialogRef.disableClose).toBe(true);
  });

  it('shows why it could not merge, without closing', async () => {
    api.mergeCustomers.mockReturnValue(
      throwError(
        () => new ApiError(409, { detail: 'Los dos clientes tienen estos contactos: Ana.' }),
      ),
    );
    const { fixture, element } = await render(5);

    element.querySelectorAll('button')[1].click();
    await settle(fixture);

    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'Los dos clientes tienen',
    );
    expect(close).not.toHaveBeenCalled();
  });
});
