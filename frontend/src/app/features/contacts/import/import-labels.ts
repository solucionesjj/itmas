import { StatusTone } from '../../../shared/models/status-tone';
import { ImportField, ImportRow, ImportRowStatus } from '../data/contacts.models';

/** Texts of the import of contacts (SPEC-0013 §8.2). */

export const STATUS_LABELS: Readonly<Record<ImportRowStatus, string>> = {
  new: 'Nuevo',
  existing: 'Ya existe',
  repeated: 'Repetido',
  invalid: 'Con errores',
};

export const STATUS_TONES: Readonly<Record<ImportRowStatus, StatusTone>> = {
  new: 'positive',
  existing: 'neutral',
  repeated: 'warning',
  invalid: 'risk',
};

/** The data of a row, in the order of the template. */
export const IMPORT_FIELDS: readonly { readonly field: ImportField; readonly label: string }[] = [
  { field: 'customer', label: 'Cliente' },
  { field: 'name', label: 'Contacto' },
  { field: 'position', label: 'Cargo' },
  { field: 'area', label: 'Área' },
  { field: 'email', label: 'Correo' },
  { field: 'primaryPhone', label: 'Teléfono principal' },
  { field: 'secondaryPhone', label: 'Teléfono secundario' },
  { field: 'whatsApp', label: 'WhatsApp' },
  { field: 'notes', label: 'Notas' },
];

export type RowFilter = ImportRowStatus | 'different' | 'duplicates' | 'withoutData' | 'all';

export const ROW_FILTERS: readonly {
  readonly id: RowFilter;
  readonly label: string;
  readonly matches: (row: ImportRow) => boolean;
}[] = [
  { id: 'invalid', label: 'Con errores', matches: (row) => row.status === 'invalid' },
  { id: 'new', label: 'Nuevos', matches: (row) => row.status === 'new' },
  { id: 'existing', label: 'Ya existen', matches: (row) => row.status === 'existing' },
  { id: 'repeated', label: 'Repetidos en el archivo', matches: (row) => row.status === 'repeated' },
  {
    id: 'different',
    label: 'Omitidos con datos distintos',
    matches: (row) => row.differentFields.length > 0,
  },
  { id: 'duplicates', label: 'Posibles repetidos', matches: (row) => row.possibleDuplicate },
  {
    id: 'withoutData',
    label: 'Sin datos de contacto',
    matches: (row) => row.withoutContactData,
  },
  { id: 'all', label: 'Todas las filas', matches: () => true },
];

/** `1 contacto`, `2 contactos`. */
export const counted = (count: number, one: string, many: string): string =>
  `${count} ${count === 1 ? one : many}`;

export const importedText = (count: number): string =>
  count === 1 ? 'Se importó 1 contacto.' : `Se importaron ${count} contactos.`;

/** Why a row is or is not imported, in one text. */
export function reasonOf(row: ImportRow): string {
  switch (row.status) {
    case 'invalid':
      return row.messages.join(' ');
    case 'existing':
      return row.differentFields.length > 0
        ? 'Ya existe y no se modifica. Revisa los datos distintos.'
        : 'Ya existe y no se modifica.';
    case 'repeated':
      return row.differentFields.length > 0
        ? 'Es el mismo contacto de una fila anterior. Revisa los datos distintos.'
        : 'Es el mismo contacto de una fila anterior.';
    case 'new':
      return [
        row.possibleDuplicate ? 'Otro contacto de este cliente tiene el mismo correo.' : '',
        row.withoutContactData ? 'No tiene teléfono, correo ni WhatsApp.' : '',
      ]
        .filter(Boolean)
        .join(' ');
  }
}
