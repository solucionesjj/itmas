import { BreakpointObserver } from '@angular/cdk/layout';
import { NgTemplateOutlet } from '@angular/common';
import { Component, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import {
  EMPTY,
  Subject,
  catchError,
  combineLatest,
  debounceTime,
  distinctUntilChanged,
  filter,
  map,
  of,
  startWith,
  switchMap,
  tap,
} from 'rxjs';
import { AuthService } from '../../../auth/services/auth-service';
import { ApiError } from '../../../core/models/api-error';
import { problemMessage } from '../../../core/models/problem-message';
import { NotificationService } from '../../../core/services/notification-service';
import { confirm } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { CustomerField } from '../components/customer-field';
import { EmailAction } from '../components/email-action';
import { PhoneActions } from '../components/phone-actions';
import { areaKey } from '../data/contact-format';
import { ContactQuery, ContactsApi } from '../data/contacts-api';
import {
  Contact,
  ContactAreas,
  ContactSort,
  Customer,
  LIMITS,
  Paged,
} from '../data/contacts.models';
import { ContactDetailData, ContactDetailDialog } from './contact-detail-dialog';
import { ContactFormData, ContactFormDialog } from './contact-form-dialog';

/** The "Sin área" choice of the filter. No area can be this: the API does not admit control characters. */
export const WITHOUT_AREA = '\n';

const COLUMNS = ['customer', 'name', 'position', 'area', 'phone', 'email'];
const MANAGED_COLUMNS = [...COLUMNS, 'actions'];

/**
 * Emergency contacts of every customer (SPEC-0013 §8.1): find who to call, copy their data and call from the row. The filters
 * are only here and never in the address, as they can have personal data (§11).
 */
@Component({
  selector: 'app-contacts-page',
  imports: [
    CustomerField,
    EmailAction,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    MatSortModule,
    MatTableModule,
    NgTemplateOutlet,
    PhoneActions,
    RouterLink,
  ],
  templateUrl: './contacts-page.html',
  styleUrl: '../contacts-page.scss',
})
export class ContactsPage {
  private readonly api = inject(ContactsApi);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly notifications = inject(NotificationService);

  protected readonly withoutArea = WITHOUT_AREA;
  protected readonly maxSearch = LIMITS.search;

  /** What is filtered. The box keeps what was typed, also its spaces: rewriting it would join the words (RF-2). */
  protected readonly search = signal('');
  private readonly searchBox = viewChild.required<ElementRef<HTMLInputElement>>('searchBox');
  protected readonly customer = signal<Customer | null>(null);
  protected readonly area = signal('');
  protected readonly sort = signal<{ active: ContactSort; descending: boolean }>({
    active: 'customer',
    descending: false,
  });
  protected readonly pageIndex = signal(0);
  protected readonly pageSize = signal(20);

  protected readonly areas = signal<ContactAreas>({ items: [], withoutArea: 0 });
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly result = signal<Paged<Contact> | null>(null);
  protected readonly typed = new Subject<string>();
  private readonly reload = new Subject<void>();

  protected readonly canManage = computed(() => this.auth.hasPermission('contacts.manage'));
  protected readonly filtered = computed(
    () => this.search() !== '' || this.customer() !== null || this.area() !== '',
  );
  /** Under 720 px each contact is a single cell (RNF-2). */
  protected readonly narrow = toSignal(
    inject(BreakpointObserver)
      .observe('(max-width: 719.98px)')
      .pipe(map((state) => state.matches)),
    { initialValue: false },
  );
  protected readonly columns = computed(() =>
    this.narrow() ? ['contact'] : this.canManage() ? MANAGED_COLUMNS : COLUMNS,
  );

  private readonly query = computed<ContactQuery>(() => ({
    search: this.search(),
    customerId: this.customer()?.id ?? '',
    area: this.area() === WITHOUT_AREA ? '' : this.area(),
    withoutArea: this.area() === WITHOUT_AREA,
    sort: this.sort().active,
    descending: this.sort().descending,
    page: this.pageIndex() + 1,
    pageSize: this.pageSize(),
  }));

  constructor() {
    const reload = this.reload.pipe(startWith(undefined));

    this.typed
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((text) => {
        this.pageIndex.set(0);
        this.search.set(text.trim());
      });

    combineLatest([toObservable(this.query), reload])
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.failed.set(false);
        }),
        switchMap(([query]) =>
          this.api.searchContacts(query).pipe(
            catchError(() => {
              this.failed.set(true);
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((result) => {
        this.result.set(result);
        this.loading.set(false);
        // The last contact of the last page was deleted.
        if (result && result.items.length === 0 && result.total > 0) {
          this.pageIndex.set(Math.ceil(result.total / this.pageSize()) - 1);
        }
      });

    // The areas of the chosen customer (RF-4). The chosen one is dropped when that customer does not have it,
    // and followed when it is now written in another way (RN-5).
    combineLatest([toObservable(this.customer), reload])
      .pipe(
        switchMap(([customer]) => this.api.listAreas(customer?.id).pipe(catchError(() => EMPTY))),
        takeUntilDestroyed(),
      )
      .subscribe((areas) => {
        this.areas.set(areas);
        const area = this.area();
        const found =
          area === WITHOUT_AREA
            ? areas.withoutArea > 0 && WITHOUT_AREA
            : areas.items.find((item) => areaKey(item.name) === areaKey(area))?.name;
        if (area && found !== area) {
          this.onArea(found || '');
        }
      });
  }

  protected onCustomer(customer: Customer | null): void {
    this.pageIndex.set(0);
    this.customer.set(customer);
  }

  protected onArea(area: string): void {
    this.pageIndex.set(0);
    this.area.set(area);
  }

  protected onSort(event: Sort): void {
    const active = (event.direction ? event.active : 'customer') as ContactSort;
    this.pageIndex.set(0);
    this.sort.set({ active, descending: event.direction === 'desc' });
  }

  protected onPage(event: PageEvent): void {
    this.pageSize.set(event.pageSize);
    this.pageIndex.set(event.pageIndex);
  }

  protected clearFilters(): void {
    this.pageIndex.set(0);
    this.searchBox().nativeElement.value = '';
    this.typed.next('');
    this.search.set('');
    this.customer.set(null);
    this.area.set('');
  }

  protected retry(): void {
    this.reload.next();
  }

  /** The phone of the list: the primary one or, without it, the secondary (RF-9). */
  protected phoneOf(contact: Contact) {
    return contact.primaryPhone ?? contact.secondaryPhone;
  }

  protected onRow(contact: Contact): void {
    // Selecting a text of the row to copy it by hand also ends in a click.
    if (!window.getSelection()?.toString()) {
      this.open(contact);
    }
  }

  protected open(contact: Contact): void {
    this.dialog.open<ContactDetailDialog, ContactDetailData>(ContactDetailDialog, {
      data: { contact },
    });
  }

  protected create(): void {
    this.openForm({ contact: null, etag: '', customer: this.customer() }).subscribe(() => {
      this.notifications.info('Contacto creado.');
      this.reload.next();
    });
  }

  protected edit(contact: Contact): void {
    this.api
      .getContact(contact.id)
      .pipe(
        catchError((error: unknown) => {
          const gone = error instanceof ApiError && error.status === 404;
          this.notifications.error(
            gone
              ? 'El contacto ya no existe.'
              : problemMessage(error, 'No se pudo cargar el contacto.'),
          );
          if (gone) {
            this.reload.next();
          }
          return EMPTY;
        }),
        switchMap(({ value, etag }) => this.openForm({ contact: value, etag, customer: null })),
      )
      .subscribe(() => {
        this.notifications.info('Contacto actualizado.');
        this.reload.next();
      });
  }

  protected delete(contact: Contact): void {
    confirm(this.dialog, {
      title: 'Eliminar contacto',
      message: `Se eliminará a ${contact.name} de ${contact.customerName}. No se puede deshacer.`,
      confirmLabel: 'Eliminar',
    })
      .pipe(
        filter((confirmed) => confirmed === true),
        switchMap(() => this.api.deleteContact(contact.id)),
      )
      .subscribe({
        next: () => {
          this.notifications.info('Contacto eliminado.');
          this.reload.next();
        },
        error: (error: unknown) => {
          this.notifications.error(problemMessage(error, 'No se pudo eliminar el contacto.'));
          this.reload.next();
        },
      });
  }

  private openForm(data: ContactFormData) {
    return this.dialog
      .open<ContactFormDialog, ContactFormData, Contact>(ContactFormDialog, { data })
      .afterClosed()
      .pipe(filter((saved) => saved !== undefined));
  }
}
