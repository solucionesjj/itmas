import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { Subject, of, throwError } from 'rxjs';
import { ApiError } from '../../../core/models/api-error';
import { ContactsApi } from '../data/contacts-api';
import { customerOf, pageOf } from '../data/contacts-fixtures';
import { Customer } from '../data/contacts.models';
import { CustomerNameDialog } from './customer-name-dialog';
import { MergeCustomersDialog } from './merge-customers-dialog';

describe('CustomerNameDialog (SPEC-0013 RF-14, RF-14b)', () => {
  const api = {
    searchCustomers: vi.fn(),
    createCustomer: vi.fn(),
    renameCustomer: vi.fn(),
    mergeCustomers: vi.fn(),
  };
  const dialog = { open: vi.fn() };
  const close = vi.fn();
  const dialogRef = { close, disableClose: false };
  const source = customerOf({ id: 'k1', name: 'Acme', contactCount: 5, revision: 2 });
  const target = customerOf({ id: 'k2', name: 'ACME S.A.S.', contactCount: 3 });
  const merge = {
    dryRun: true,
    target,
    movedContacts: 5,
    conflictingContacts: [],
  };
  const exists = throwError(
    () => new ApiError(409, { detail: 'Ya existe el cliente «ACME S.A.S.».' }),
  );

  beforeEach(() => {
    Object.values(api).forEach((method) => method.mockReset());
    dialog.open.mockReset().mockReturnValue({ afterClosed: () => of(true) });
    close.mockReset();
  });

  const settle = async (fixture: ComponentFixture<unknown>) => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const saveAs = async (name: string, customer: Customer | null) => {
    TestBed.configureTestingModule({
      providers: [
        { provide: ContactsApi, useValue: api },
        { provide: MatDialog, useValue: dialog },
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { customer } },
      ],
    });
    const fixture = TestBed.createComponent(CustomerNameDialog);
    await settle(fixture);
    const element = fixture.nativeElement as HTMLElement;
    const input = element.querySelector('input')!;
    expect(input.value).toBe(customer?.name ?? '');
    input.value = name;
    input.dispatchEvent(new Event('input'));
    element.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await settle(fixture);
    return element;
  };

  it('creates a customer', async () => {
    api.createCustomer.mockReturnValue(of(source));

    await saveAs(' Acme ', null);

    expect(api.createCustomer).toHaveBeenCalledWith('Acme');
    expect(close).toHaveBeenCalledWith(source);
  });

  it('cannot be closed while it saves', async () => {
    api.createCustomer.mockReturnValue(new Subject());

    await saveAs('Acme', null);

    expect(dialogRef.disableClose).toBe(true);
  });

  it('asks for a name', async () => {
    const element = await saveAs('  ', null);

    expect(element.querySelector('mat-error')?.textContent).toContain('El nombre es obligatorio.');
    expect(api.createCustomer).not.toHaveBeenCalled();
  });

  it('CA-8: creating a repeated customer does not offer to merge', async () => {
    api.createCustomer.mockReturnValue(exists);

    const element = await saveAs('Acme SAS', null);

    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'Ya existe el cliente «ACME S.A.S.».',
    );
    expect(dialog.open).not.toHaveBeenCalled();
    expect(close).not.toHaveBeenCalled();
  });

  it('CA-27: renames without offering to merge', async () => {
    const renamed = { ...source, name: 'ACME' };
    api.renameCustomer.mockReturnValue(of(renamed));

    await saveAs('ACME', source);

    expect(api.renameCustomer).toHaveBeenCalledWith('k1', '"2"', 'ACME');
    expect(dialog.open).not.toHaveBeenCalled();
    expect(close).toHaveBeenCalledWith(renamed);
  });

  it('CA-25: offers to merge when the name is the one of another customer', async () => {
    api.renameCustomer.mockReturnValue(exists);
    api.searchCustomers.mockReturnValue(of(pageOf([target])));
    api.mergeCustomers.mockReturnValue(of(merge));

    await saveAs('ACME SAS', source);

    expect(api.searchCustomers).toHaveBeenCalledWith({ name: 'ACME SAS', page: 1, pageSize: 1 });
    expect(api.mergeCustomers.mock.calls).toEqual([['k1', '"2"', 'k2', true]]);
    expect(dialog.open).toHaveBeenCalledWith(MergeCustomersDialog, {
      data: { source, target, preview: merge },
    });
    expect(close).toHaveBeenCalledWith(merge.target);
  });

  it('CA-25: without confirming, it stays open and nothing changes', async () => {
    api.renameCustomer.mockReturnValue(exists);
    api.searchCustomers.mockReturnValue(of(pageOf([target])));
    api.mergeCustomers.mockReturnValue(of(merge));
    dialog.open.mockReturnValue({ afterClosed: () => of(undefined) });

    const element = await saveAs('ACME SAS', source);

    expect(close).not.toHaveBeenCalled();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Ya existe el cliente');
    expect(element.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
  });

  it('shows the error received when the other customer is no longer there', async () => {
    api.renameCustomer.mockReturnValue(exists);
    api.searchCustomers.mockReturnValue(of(pageOf([])));

    const element = await saveAs('ACME SAS', source);

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Ya existe el cliente');
    expect(dialog.open).not.toHaveBeenCalled();
  });
});
