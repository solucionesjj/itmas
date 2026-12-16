import { MatPaginatorIntl } from '@angular/material/paginator';
import { Routes } from '@angular/router';
import { permissionGuard } from '../../auth/guards/permission-guard';
import { SpanishPaginatorIntl } from '../../core/i18n/spanish-paginator-intl';

/**
 * Emergency contacts of the customers (SPEC-0013 §11). Every screen needs `contacts.read`, and the ones that change something
 * `contacts.manage` too. UX only: the API enforces them.
 */
const READ = 'contacts.read';
const guard = (...permissions: string[]) => ({
  canActivate: [permissionGuard],
  data: { permission: [READ, ...permissions] },
});

export default [
  {
    path: '',
    // Route-level provider: keeps the paginator out of the initial bundle.
    providers: [{ provide: MatPaginatorIntl, useClass: SpanishPaginatorIntl }],
    children: [
      {
        path: '',
        title: 'Contactos de emergencia',
        ...guard(),
        loadComponent: () => import('./list/contacts-page').then((m) => m.ContactsPage),
      },
      {
        path: 'customers',
        title: 'Clientes',
        ...guard('contacts.manage'),
        loadComponent: () => import('./customers/customers-page').then((m) => m.CustomersPage),
      },
      {
        path: 'import',
        title: 'Importar contactos',
        ...guard('contacts.manage'),
        loadComponent: () => import('./import/import-page').then((m) => m.ImportPage),
      },
    ],
  },
] satisfies Routes;
