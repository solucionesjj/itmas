import { OverlayContainer } from '@angular/cdk/overlay';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { ApiError } from '../../../core/models/api-error';
import { FileDownload } from '../../../core/services/file-download';
import { ContactsApi } from '../data/contacts-api';
import { importResultOf, importRowOf } from '../data/contacts-fixtures';
import { ImportPage } from './import-page';

describe('ImportPage (SPEC-0013 §8.2)', () => {
  const api = { importContacts: vi.fn(), downloadTemplate: vi.fn() };
  const download = { save: vi.fn() };

  const rows = [
    importRowOf({ row: 2, name: 'Ana Ruiz' }),
    importRowOf({
      row: 3,
      name: 'Luis Mora',
      email: null,
      primaryPhone: null,
      withoutContactData: true,
    }),
    importRowOf({ row: 4, name: 'Ana María', possibleDuplicate: true }),
    importRowOf({
      row: 12,
      name: 'Eva Díaz',
      status: 'existing',
      differentFields: ['primaryPhone'],
    }),
    importRowOf({ row: 13, name: 'Leo Paz', status: 'existing' }),
    importRowOf({ row: 14, name: 'Ana Ruiz', status: 'repeated' }),
    importRowOf({
      row: 31,
      name: null,
      status: 'invalid',
      messages: ['El nombre es obligatorio.', 'El correo no es válido.'],
    }),
  ];
  const preview = importResultOf(rows, {
    newCustomers: ['Cliente C', 'Cliente D'],
    ignoredColumns: ['Ciudad', 'Columna K (sin encabezado)'],
  });

  beforeEach(() => {
    api.importContacts.mockReset().mockReturnValue(of(preview));
    api.downloadTemplate.mockReset().mockReturnValue(of(new Blob(['x'])));
    download.save.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ContactsApi, useValue: api },
        { provide: FileDownload, useValue: download },
      ],
    });
  });

  const settle = async (fixture: ComponentFixture<ImportPage>) => {
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const render = async () => {
    const fixture = TestBed.createComponent(ImportPage);
    await settle(fixture);
    return {
      fixture,
      page: fixture.componentInstance,
      element: fixture.nativeElement as HTMLElement,
    };
  };

  /** Chooses a file as the browser does; returns the input, to see that it is emptied. */
  const choose = async (
    { fixture, element }: { fixture: ComponentFixture<ImportPage>; element: HTMLElement },
    file: File,
  ) => {
    const input = element.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    const emptied = vi.fn();
    Object.defineProperty(input, 'value', { set: emptied, get: () => '', configurable: true });
    input.dispatchEvent(new Event('change'));
    await settle(fixture);
    return emptied;
  };

  const fileOf = (content = 'xlsx', name = 'contactos.xlsx') => new File([content], name);
  const text = (node: Element | null) => node?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const tableRows = (element: HTMLElement) =>
    [...element.querySelectorAll('tr.mat-mdc-row')].map((row) =>
      [...row.querySelectorAll('td')].map(text),
    );
  const button = (element: HTMLElement, label: RegExp) =>
    [...element.querySelectorAll('button')].find((item) => label.test(text(item)));

  it('RF-15: downloads the template', async () => {
    const { element } = await render();

    button(element, /Descargar plantilla/)!.click();

    expect(download.save).toHaveBeenCalledWith(expect.any(Blob), 'plantilla-contactos.xlsx');
  });

  it('CA-13: the preview asks for dryRun and nothing is imported without confirming', async () => {
    const view = await render();

    await choose(view, fileOf());

    expect(api.importContacts).toHaveBeenCalledTimes(1);
    expect(api.importContacts.mock.lastCall![1]).toBe(true);
    expect(text(view.element)).toContain('contactos.xlsx');
  });

  it('CA-15: shows counts, new customers, ignored columns and each row with its number and reason', async () => {
    const view = await render();
    await choose(view, fileOf());
    const all = text(view.element);

    expect(all).toContain('3 nuevos');
    expect(all).toContain('2 ya existen, 1 con datos distintos (no se modifican)');
    expect(all).toContain('1 repetido en el archivo (se omite)');
    expect(all).toContain('1 con errores (no se importa)');
    // Apart from the counts, to notice a customer that is badly written (§8.2).
    expect(text(view.element.querySelector('.new-customers'))).toBe(
      'Revisa Se crearán 2 clientes: Cliente C, Cliente D. Comprueba que no sean clientes que ya existen, mal escritos.',
    );
    expect(all).toContain('1 contacto nuevo no tiene teléfono, correo ni WhatsApp');
    expect(all).toContain(
      'Columnas que no se reconocen y se ignoran: Ciudad, Columna K (sin encabezado)',
    );

    // It opens with the errors.
    const [row, ...others] = tableRows(view.element);
    expect(others).toEqual([]);
    expect(row[0]).toBe('31');
    expect(row[1]).toBe('Con errores');
    expect(row.at(-1)).toBe('El nombre es obligatorio. El correo no es válido.');
    expect(row).toContain('ana@a.example');
  });

  it('opens with the new contacts when there are no errors', async () => {
    api.importContacts.mockReturnValue(of(importResultOf(rows.slice(0, 5))));
    const view = await render();
    await choose(view, fileOf());

    expect(tableRows(view.element).map((row) => row[0])).toEqual(['2', '3', '4']);
  });

  it.each([
    ['existing', ['12', '13']],
    ['repeated', ['14']],
    ['different', ['12']],
    ['duplicates', ['4']],
    ['withoutData', ['3']],
    ['all', ['2', '3', '4', '12', '13', '14', '31']],
  ] as const)('CA-16: filters the rows: %s', async (filter, expected) => {
    const view = await render();
    await choose(view, fileOf());

    view.page['show'](filter);
    await settle(view.fixture);

    expect(tableRows(view.element).map((row) => row[0])).toEqual(expected);
  });

  it('CA-16: the filter is chosen in its list, with how many rows it has', async () => {
    const view = await render();
    await choose(view, fileOf());

    view.element.querySelector<HTMLElement>('.row-filter .mat-mdc-select-trigger')!.click();
    await settle(view.fixture);
    const options = [
      ...TestBed.inject(OverlayContainer)
        .getContainerElement()
        .querySelectorAll<HTMLElement>('mat-option'),
    ];
    expect(options.map(text)).toContain('Repetidos en el archivo (1)');
    options.find((option) => text(option).startsWith('Repetidos'))!.click();
    await settle(view.fixture);

    expect(tableRows(view.element).map((row) => row[0])).toEqual(['14']);
  });

  it('CA-15, CA-16: tells the reason of each row', async () => {
    const view = await render();
    await choose(view, fileOf());
    view.page['show']('all');
    await settle(view.fixture);

    expect(tableRows(view.element).map((row) => [row[0], row.at(-1)])).toEqual([
      ['2', '—'],
      ['3', 'No tiene teléfono, correo ni WhatsApp.'],
      ['4', 'Otro contacto de este cliente tiene el mismo correo.'],
      ['12', 'Ya existe y no se modifica. Revisa los datos distintos.'],
      ['13', 'Ya existe y no se modifica.'],
      ['14', 'Es el mismo contacto de una fila anterior.'],
      ['31', 'El nombre es obligatorio. El correo no es válido.'],
    ]);
  });

  it('imports once although the button is pressed twice', async () => {
    const view = await render();
    await choose(view, fileOf());
    api.importContacts.mockClear().mockReturnValue(new Subject());

    const confirm = button(view.element, /Importar 3 contactos/)!;
    confirm.click();
    confirm.click();
    await settle(view.fixture);

    expect(api.importContacts).toHaveBeenCalledTimes(1);
    expect(confirm.disabled).toBe(true);
  });

  it('CA-17: says that an empty template has no contacts', async () => {
    api.importContacts.mockReturnValue(of(importResultOf([])));
    const view = await render();
    await choose(view, fileOf());

    expect(text(view.element.querySelector('table'))).toContain('El archivo no tiene contactos.');
    expect(button(view.element, /Importar 0 contactos/)!.disabled).toBe(true);
  });

  it('CA-14: marks with words which data differ', async () => {
    const view = await render();
    await choose(view, fileOf());
    view.page['show']('different');
    await settle(view.fixture);

    const [row] = tableRows(view.element);
    expect(row).toContain('300 000 0001 distinto');
    expect(row).toContain('ana@a.example');
  });

  it('confirms with the same bytes that were previewed', async () => {
    const view = await render();
    await choose(view, fileOf('original'));

    button(view.element, /Importar 3 contactos/)!.click();
    await settle(view.fixture);

    const [[previewed], [confirmed, dryRun]] = api.importContacts.mock.calls;
    expect(dryRun).toBe(false);
    expect(confirmed).toBe(previewed);
    expect(new TextDecoder().decode(confirmed)).toBe('original');
  });

  it('reads the same file again when it is chosen twice', async () => {
    const view = await render();
    const emptied = await choose(view, fileOf('con un error'));
    expect(emptied).toHaveBeenCalledWith('');

    await choose(view, fileOf('corregido'));

    expect(
      api.importContacts.mock.calls.map(([content]) => new TextDecoder().decode(content)),
    ).toEqual(['con un error', 'corregido']);
  });

  it('CA-18: rejects a file over 1 MB without uploading it', async () => {
    const view = await render();

    await choose(view, fileOf('x'.repeat(1_048_577)));

    expect(text(view.element.querySelector('[role="alert"]'))).toContain(
      'El archivo supera 1 MB. Divídelo en varios.',
    );
    expect(api.importContacts).not.toHaveBeenCalled();
  });

  it('CA-18: rejects a file that is not .xlsx, and shows the answer of the API', async () => {
    const unreadable =
      'No se pudo leer el archivo. Guárdalo como libro de Excel (.xlsx) sin contraseña.';
    const view = await render();
    await choose(view, fileOf('x', 'contactos.xls'));
    expect(text(view.element.querySelector('[role="alert"]'))).toContain(unreadable);
    expect(api.importContacts).not.toHaveBeenCalled();

    api.importContacts.mockReturnValue(
      throwError(() => new ApiError(422, { detail: 'Falta la columna «Cliente».' })),
    );
    await choose(view, fileOf('x', 'CONTACTOS.XLSX'));
    expect(text(view.element.querySelector('[role="alert"]'))).toContain(
      'Falta la columna «Cliente».',
    );
  });

  it('forgets the previous preview when the next file is not valid', async () => {
    const view = await render();
    await choose(view, fileOf());
    await choose(view, fileOf('x', 'nota.txt'));

    expect(button(view.element, /Importar \d/)).toBeUndefined();
    expect(tableRows(view.element)).toEqual([]);
  });

  it('disables the import without new contacts, and writes well a single one', async () => {
    api.importContacts.mockReturnValue(of(importResultOf(rows.slice(3))));
    const view = await render();
    await choose(view, fileOf());
    expect(button(view.element, /Importar 0 contactos/)!.disabled).toBe(true);

    api.importContacts.mockReturnValue(of(importResultOf(rows.slice(0, 1))));
    await choose(view, fileOf());
    expect(button(view.element, /Importar 1 contacto$/)!.disabled).toBe(false);
  });

  it('RF-18: shows the final result, which is the one of the API and not the preview', async () => {
    const view = await render();
    await choose(view, fileOf());
    api.importContacts.mockReturnValue(
      of(
        importResultOf(rows.slice(0, 2), {
          dryRun: false,
          importId: 'i1',
          newCustomers: ['Cliente C'],
        }),
      ),
    );

    button(view.element, /Importar 3 contactos/)!.click();
    await settle(view.fixture);

    expect(text(view.element)).toContain('Se importaron 2 contactos.');
    expect(text(view.element)).toContain('Se creó 1 cliente: Cliente C');
    expect(button(view.element, /^.*Importar \d/)).toBeUndefined();
    expect(button(view.element, /Importar otro archivo/)).toBeDefined();
  });

  it('announces the preview and the result in a region that is always there', async () => {
    const view = await render();
    const region = view.element.querySelector('[role="status"]')!;
    expect(text(region)).toBe('');

    await choose(view, fileOf());
    expect(text(region)).toBe(
      'Vista previa lista: 3 nuevos, 2 ya existen, 1 repetido, 1 con errores.',
    );

    api.importContacts.mockReturnValue(of(importResultOf(rows.slice(0, 1), { dryRun: false })));
    button(view.element, /Importar 3 contactos/)!.click();
    await settle(view.fixture);
    expect(text(region)).toBe('Se importó 1 contacto.');
  });

  it('does not lose the focus when its button disappears', async () => {
    const view = await render();
    document.body.append(view.element);
    await choose(view, fileOf());
    button(view.element, /^Cancelar$/)!.click();
    await settle(view.fixture);
    expect(text(document.activeElement)).toContain('Elegir archivo de Excel');

    await choose(view, fileOf());
    api.importContacts.mockReturnValue(of(importResultOf(rows.slice(0, 1), { dryRun: false })));
    button(view.element, /Importar 3 contactos/)!.click();
    await settle(view.fixture);
    expect(text(document.activeElement)).toBe('Se importó 1 contacto.');
  });

  it('cancels the preview without importing', async () => {
    const view = await render();
    await choose(view, fileOf());

    button(view.element, /^Cancelar$/)!.click();
    await settle(view.fixture);

    expect(tableRows(view.element)).toEqual([]);
    expect(text(view.element)).not.toContain('contactos.xlsx');
    expect(api.importContacts).toHaveBeenCalledTimes(1);
  });

  it('a conflict when confirming shows its message and allows to repeat', async () => {
    const view = await render();
    await choose(view, fileOf());
    api.importContacts.mockReturnValue(
      throwError(() => new ApiError(409, { detail: 'Otra persona creó un contacto igual.' })),
    );

    button(view.element, /Importar 3 contactos/)!.click();
    await settle(view.fixture);

    expect(text(view.element.querySelector('[role="alert"]'))).toContain('Otra persona creó');
    expect(button(view.element, /Importar 3 contactos/)!.disabled).toBe(false);
  });

  it('shows the text of the file as text, never as HTML', async () => {
    api.importContacts.mockReturnValue(
      of(
        importResultOf([importRowOf({ name: '<img src=x onerror=alert(1)>' })], {
          newCustomers: ['<b>x</b>'],
        }),
      ),
    );
    const view = await render();
    await choose(view, fileOf());

    expect(view.element.querySelector('td img, p b')).toBeNull();
    expect(text(view.element)).toContain('<img src=x onerror=alert(1)>');
  });
});
