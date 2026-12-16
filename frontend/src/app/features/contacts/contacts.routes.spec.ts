import { MatPaginatorIntl } from '@angular/material/paginator';
import { SpanishPaginatorIntl } from '../../core/i18n/spanish-paginator-intl';
import routes from './contacts.routes';

describe('Routes of the contacts (SPEC-0013 §7)', () => {
  const [section] = routes;

  it('CA-20: every screen needs to read the contacts, and the ones that change something to manage them', () => {
    expect(section.children?.map(({ path, data }) => [path, data?.['permission']])).toEqual([
      ['', ['contacts.read']],
      ['customers', ['contacts.read', 'contacts.manage']],
      ['import', ['contacts.read', 'contacts.manage']],
    ]);
    expect(section.children?.every(({ canActivate }) => canActivate?.length === 1)).toBe(true);
  });

  it('shows the paginator in Spanish', () => {
    expect(section.providers).toEqual([
      { provide: MatPaginatorIntl, useClass: SpanishPaginatorIntl },
    ]);
  });
});
