import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ContactsApi } from './contacts-api';
import { contactOf, customerOf, importResultOf, pageOf } from './contacts-fixtures';
import { ContactInput } from './contacts.models';

describe('ContactsApi (SPEC-0013 §12.1)', () => {
  let api: ContactsApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(ContactsApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const input: ContactInput = {
    customerId: 'k1',
    name: 'Ana Ruiz',
    position: null,
    area: null,
    email: null,
    primaryPhone: null,
    secondaryPhone: null,
    whatsApp: null,
    notes: null,
  };

  const query = {
    search: '',
    customerId: '',
    area: '',
    withoutArea: false,
    sort: 'customer',
    descending: false,
    page: 1,
    pageSize: 20,
  } as const;

  it('RF-2: searches with every filter, and leaves out the empty ones', () => {
    api
      .searchContacts({
        ...query,
        search: 'ana',
        customerId: 'k1',
        area: 'Redes',
        sort: 'area',
        descending: true,
        page: 2,
      })
      .subscribe();
    api.searchContacts({ ...query, withoutArea: true }).subscribe();

    const [all, without] = http.match((r) => r.url === '/api/v1/contacts');
    expect(all.request.params.toString()).toBe(
      'search=ana&customerId=k1&area=Redes&sort=-area&page=2&pageSize=20',
    );
    expect(without.request.params.toString()).toBe(
      'withoutArea=true&sort=customer&page=1&pageSize=20',
    );
    all.flush(pageOf([contactOf()]));
    without.flush(pageOf([]));
  });

  it('reads a contact with its version, and updates it with If-Match', async () => {
    const read = firstValueFrom(api.getContact('c1'));
    http.expectOne('/api/v1/contacts/c1').flush(contactOf(), { headers: { ETag: '"4"' } });
    expect(await read).toEqual({ value: contactOf(), etag: '"4"' });

    api.updateContact('c1', '"4"', input).subscribe();
    const update = http.expectOne('/api/v1/contacts/c1');
    expect(update.request.method).toBe('PUT');
    expect(update.request.headers.get('If-Match')).toBe('"4"');
    expect(update.request.body).toEqual(input);
    update.flush(contactOf());
  });

  it('creates and deletes contacts, and lists the areas of everybody or of a customer', () => {
    api.createContact(input).subscribe();
    const create = http.expectOne('/api/v1/contacts');
    expect(create.request.method).toBe('POST');
    create.flush(contactOf());

    api.deleteContact('c1').subscribe();
    const remove = http.expectOne('/api/v1/contacts/c1');
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null);

    api.listAreas().subscribe();
    http.expectOne('/api/v1/contact-areas').flush({ items: [], withoutArea: 0 });
    api.listAreas('k1').subscribe();
    http.expectOne('/api/v1/contact-areas?customerId=k1').flush({ items: [], withoutArea: 0 });
  });

  it('manages the customers', () => {
    api.searchCustomers({ search: 'ac', page: 1, pageSize: 20 }).subscribe();
    http.expectOne('/api/v1/customers?search=ac&page=1&pageSize=20').flush(pageOf([customerOf()]));
    api.searchCustomers({ name: 'ACME', page: 1, pageSize: 1 }).subscribe();
    http.expectOne('/api/v1/customers?name=ACME&page=1&pageSize=1').flush(pageOf([]));

    api.createCustomer('Acme').subscribe();
    const create = http.expectOne('/api/v1/customers');
    expect(create.request.body).toEqual({ name: 'Acme' });
    create.flush(customerOf());

    api.renameCustomer('k1', '"1"', 'ACME').subscribe();
    const rename = http.expectOne('/api/v1/customers/k1');
    expect([rename.request.method, rename.request.headers.get('If-Match')]).toEqual(['PUT', '"1"']);
    rename.flush(customerOf());

    api.deleteCustomer('k1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/v1/customers/k1' }).flush(null);
  });

  it('CA-25: merges with the version of the customer that disappears, and can try it first', () => {
    const merge = {
      dryRun: true,
      target: customerOf({ id: 'k2' }),
      movedContacts: 1,
      conflictingContacts: [],
    };
    api.mergeCustomers('k1', '"3"', 'k2', true).subscribe();
    const preview = http.expectOne('/api/v1/customers/k1/merge?dryRun=true');
    expect(preview.request.headers.get('If-Match')).toBe('"3"');
    expect(preview.request.body).toEqual({ targetCustomerId: 'k2' });
    preview.flush(merge);

    api.mergeCustomers('k1', '"3"', 'k2', false).subscribe();
    http.expectOne('/api/v1/customers/k1/merge?dryRun=false').flush({ ...merge, dryRun: false });
  });

  it('sends the file of the import as the body, with its type, and downloads the template', () => {
    const content = new TextEncoder().encode('xlsx').buffer;
    api.importContacts(content, true).subscribe();
    const request = http.expectOne('/api/v1/contact-imports?dryRun=true');
    expect(request.request.body).toBe(content);
    expect(request.request.headers.get('Content-Type')).toBe(
      'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
    );
    request.flush(importResultOf([]));

    api.downloadTemplate().subscribe();
    const template = http.expectOne('/api/v1/contact-imports/template');
    expect(template.request.responseType).toBe('blob');
    template.flush(new Blob());
  });
});
