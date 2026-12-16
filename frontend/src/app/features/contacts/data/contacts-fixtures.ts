import { Contact, Customer, ImportResult, ImportRow, Paged } from './contacts.models';

/** Made-up data for the tests of the contacts feature. */

export const contactOf = (changes: Partial<Contact> = {}): Contact => ({
  id: 'c1',
  customerId: 'k1',
  customerName: 'Cliente A',
  name: 'Ana Ruiz',
  position: 'Jefa de TI',
  area: 'Infraestructura',
  email: 'ana@a.example',
  primaryPhone: { number: '300 000 0001', dial: '3000000001' },
  secondaryPhone: null,
  whatsApp: null,
  notes: null,
  revision: 1,
  ...changes,
});

export const customerOf = (changes: Partial<Customer> = {}): Customer => ({
  id: 'k1',
  name: 'Cliente A',
  contactCount: 1,
  revision: 1,
  ...changes,
});

export const pageOf = <T>(items: readonly T[], total = items.length): Paged<T> => ({
  items,
  page: 1,
  pageSize: 20,
  total,
});

export const importRowOf = (changes: Partial<ImportRow> = {}): ImportRow => ({
  row: 2,
  status: 'new',
  customer: 'Cliente A',
  name: 'Ana Ruiz',
  position: null,
  area: null,
  email: 'ana@a.example',
  primaryPhone: '300 000 0001',
  secondaryPhone: null,
  whatsApp: null,
  notes: null,
  possibleDuplicate: false,
  withoutContactData: false,
  differentFields: [],
  messages: [],
  ...changes,
});

/** The counts are the ones of the rows. */
export const importResultOf = (
  rows: readonly ImportRow[],
  changes: Partial<ImportResult> = {},
): ImportResult => {
  const count = (status: ImportRow['status']) => rows.filter((row) => row.status === status).length;
  return {
    dryRun: true,
    importId: null,
    counts: {
      new: count('new'),
      existing: count('existing'),
      repeated: count('repeated'),
      invalid: count('invalid'),
    },
    newCustomers: [],
    ignoredColumns: [],
    rows,
    ...changes,
  };
};
