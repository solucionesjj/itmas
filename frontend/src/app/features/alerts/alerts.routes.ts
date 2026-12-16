import { MatPaginatorIntl } from '@angular/material/paginator';
import { Routes } from '@angular/router';
import { SpanishPaginatorIntl } from '../../core/i18n/spanish-paginator-intl';

/**
 * Alert center (SPEC-0012 §8.2). Any signed-in person can open it: what they see is filtered by the API with the permission of
 * each source, so there is no route permission. It has no entry in the side menu: people arrive from the bell.
 */
export default [
  {
    path: '',
    // Route-level provider: keeps the paginator out of the initial bundle.
    providers: [{ provide: MatPaginatorIntl, useClass: SpanishPaginatorIntl }],
    children: [
      {
        path: '',
        title: 'Alertas',
        loadComponent: () => import('./alerts-page').then((m) => m.AlertsPage),
      },
    ],
  },
] satisfies Routes;
