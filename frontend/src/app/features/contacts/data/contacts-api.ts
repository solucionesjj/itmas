import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { APP_CONFIG } from '../../../core/config/app-config';
import {
  Contact,
  ContactAreas,
  ContactInput,
  ContactSort,
  Customer,
  CustomerMerge,
  ImportResult,
  Paged,
  Versioned,
} from './contacts.models';

export interface ContactQuery {
  readonly search: string;
  /** Empty for every customer. */
  readonly customerId: string;
  readonly area: string;
  /** Only the contacts without an area; then `area` is empty. */
  readonly withoutArea: boolean;
  readonly sort: ContactSort;
  readonly descending: boolean;
  readonly page: number;
  readonly pageSize: number;
}

export interface CustomerQuery {
  readonly search?: string;
  /** The customer with this name, whatever its spelling (RN-3). */
  readonly name?: string;
  readonly page: number;
  readonly pageSize: number;
}

export const XLSX_TYPE = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';

/** The ETag of something that was read in a list. */
export const etagOf = (revision: number): string => `"${revision}"`;

/** HTTP client of the emergency contacts API (SPEC-0013 §12.1). Errors surface as `ApiError` (see core interceptors). */
@Injectable({ providedIn: 'root' })
export class ContactsApi {
  private readonly http = inject(HttpClient);
  private readonly root = inject(APP_CONFIG).apiBaseUrl + '/v1';
  private readonly contacts = `${this.root}/contacts`;
  private readonly customers = `${this.root}/customers`;
  private readonly imports = `${this.root}/contact-imports`;

  searchContacts(query: ContactQuery): Observable<Paged<Contact>> {
    return this.http.get<Paged<Contact>>(this.contacts, {
      params: params({
        search: query.search,
        customerId: query.customerId,
        area: query.area,
        withoutArea: query.withoutArea || undefined,
        sort: (query.descending ? '-' : '') + query.sort,
        page: query.page,
        pageSize: query.pageSize,
      }),
    });
  }

  getContact(id: string): Observable<Versioned<Contact>> {
    return this.http
      .get<Contact>(`${this.contacts}/${id}`, { observe: 'response' })
      .pipe(
        map((response) => ({ value: response.body!, etag: response.headers.get('ETag') ?? '' })),
      );
  }

  createContact(input: ContactInput): Observable<Contact> {
    return this.http.post<Contact>(this.contacts, input);
  }

  updateContact(id: string, etag: string, input: ContactInput): Observable<Contact> {
    return this.http.put<Contact>(`${this.contacts}/${id}`, input, {
      headers: { 'If-Match': etag },
    });
  }

  deleteContact(id: string): Observable<void> {
    return this.http.delete<void>(`${this.contacts}/${id}`);
  }

  /** The areas in use: of everybody, or of one customer. */
  listAreas(customerId?: string): Observable<ContactAreas> {
    return this.http.get<ContactAreas>(`${this.root}/contact-areas`, {
      params: params({ customerId }),
    });
  }

  searchCustomers(query: CustomerQuery): Observable<Paged<Customer>> {
    return this.http.get<Paged<Customer>>(this.customers, { params: params({ ...query }) });
  }

  createCustomer(name: string): Observable<Customer> {
    return this.http.post<Customer>(this.customers, { name });
  }

  renameCustomer(id: string, etag: string, name: string): Observable<Customer> {
    return this.http.put<Customer>(
      `${this.customers}/${id}`,
      { name },
      { headers: { 'If-Match': etag } },
    );
  }

  deleteCustomer(id: string): Observable<void> {
    return this.http.delete<void>(`${this.customers}/${id}`);
  }

  /** Moves the contacts of a customer to another one and deletes it; with `dryRun` it only tells what would happen (RN-15). */
  mergeCustomers(
    sourceId: string,
    etag: string,
    targetId: string,
    dryRun: boolean,
  ): Observable<CustomerMerge> {
    return this.http.post<CustomerMerge>(
      `${this.customers}/${sourceId}/merge`,
      { targetCustomerId: targetId },
      { headers: { 'If-Match': etag }, params: params({ dryRun }) },
    );
  }

  /** The body is the file itself; with `dryRun` it only tells what would happen (RF-16). */
  importContacts(content: ArrayBuffer, dryRun: boolean): Observable<ImportResult> {
    return this.http.post<ImportResult>(this.imports, content, {
      headers: { 'Content-Type': XLSX_TYPE },
      params: params({ dryRun }),
    });
  }

  downloadTemplate(): Observable<Blob> {
    return this.http.get(`${this.imports}/template`, { responseType: 'blob' });
  }
}

/** Leaves out the empty values: the API then uses its defaults. */
function params(values: Record<string, string | number | boolean | undefined>): HttpParams {
  return Object.entries(values).reduce(
    (all, [name, value]) => (value === undefined || value === '' ? all : all.set(name, value)),
    new HttpParams(),
  );
}
