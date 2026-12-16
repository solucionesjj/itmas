/** JSON of the emergency contacts API (SPEC-0013 §12). */

export interface Phone {
  /** The number as it was written. */
  readonly number: string;
  /** The number to dial: only digits, with the leading plus if it has one (RN-6). */
  readonly dial: string;
}

export interface Contact {
  readonly id: string;
  readonly customerId: string;
  readonly customerName: string;
  readonly name: string;
  readonly position: string | null;
  readonly area: string | null;
  readonly email: string | null;
  readonly primaryPhone: Phone | null;
  readonly secondaryPhone: Phone | null;
  readonly whatsApp: string | null;
  readonly notes: string | null;
  readonly revision: number;
}

export interface ContactInput {
  readonly customerId: string;
  readonly name: string;
  readonly position: string | null;
  readonly area: string | null;
  readonly email: string | null;
  readonly primaryPhone: string | null;
  readonly secondaryPhone: string | null;
  readonly whatsApp: string | null;
  readonly notes: string | null;
}

export interface Customer {
  readonly id: string;
  readonly name: string;
  readonly contactCount: number;
  readonly revision: number;
}

export interface ContactAreas {
  readonly items: readonly { readonly name: string; readonly count: number }[];
  /** How many contacts have no area. */
  readonly withoutArea: number;
}

export interface CustomerMerge {
  readonly dryRun: boolean;
  /** The customer that stays, with the contacts it has now: in a dry run, the ones before merging. */
  readonly target: Customer;
  readonly movedContacts: number;
  readonly conflictingContacts: readonly string[];
}

export type ImportRowStatus = 'new' | 'existing' | 'repeated' | 'invalid';

/** The data of a contact in a row of the file, as text. */
export type ImportField =
  | 'customer'
  | 'name'
  | 'position'
  | 'area'
  | 'email'
  | 'primaryPhone'
  | 'secondaryPhone'
  | 'whatsApp'
  | 'notes';

export interface ImportRow extends Readonly<Record<ImportField, string | null>> {
  readonly row: number;
  readonly status: ImportRowStatus;
  readonly possibleDuplicate: boolean;
  readonly withoutContactData: boolean;
  readonly differentFields: readonly ImportField[];
  readonly messages: readonly string[];
}

export interface ImportResult {
  readonly dryRun: boolean;
  readonly importId: string | null;
  readonly counts: Readonly<Record<ImportRowStatus, number>>;
  readonly newCustomers: readonly string[];
  readonly ignoredColumns: readonly string[];
  readonly rows: readonly ImportRow[];
}

export interface Paged<T> {
  readonly items: readonly T[];
  readonly page: number;
  readonly pageSize: number;
  readonly total: number;
}

/** A value with the ETag needed to update it (optimistic concurrency). */
export interface Versioned<T> {
  readonly value: T;
  readonly etag: string;
}

export type ContactSort = 'customer' | 'name' | 'area';

export const LIMITS = {
  customer: 150,
  name: 120,
  position: 120,
  area: 80,
  email: 254,
  phone: 40,
  whatsApp: 60,
  notes: 1000,
  search: 100,
  importBytes: 1_048_576,
} as const;
