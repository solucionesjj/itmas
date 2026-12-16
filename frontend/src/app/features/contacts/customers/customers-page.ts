import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import {
  Subject,
  catchError,
  combineLatest,
  debounceTime,
  distinctUntilChanged,
  filter,
  of,
  startWith,
  switchMap,
  tap,
} from 'rxjs';
import { problemMessage } from '../../../core/models/problem-message';
import { NotificationService } from '../../../core/services/notification-service';
import { confirm } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ContactsApi } from '../data/contacts-api';
import { Customer, LIMITS, Paged } from '../data/contacts.models';
import { CustomerNameData, CustomerNameDialog } from './customer-name-dialog';

/** Customers of the contacts (SPEC-0013 RF-14): create, rename, merge the repeated ones and delete the ones without contacts. */
@Component({
  selector: 'app-customers-page',
  imports: [
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatTableModule,
    RouterLink,
  ],
  templateUrl: './customers-page.html',
  styleUrl: '../contacts-page.scss',
})
export class CustomersPage {
  private readonly api = inject(ContactsApi);
  private readonly dialog = inject(MatDialog);
  private readonly notifications = inject(NotificationService);

  protected readonly columns = ['name', 'contactCount', 'actions'];
  protected readonly maxSearch = LIMITS.search;
  protected readonly search = signal('');
  protected readonly pageIndex = signal(0);
  protected readonly pageSize = signal(20);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly result = signal<Paged<Customer> | null>(null);
  protected readonly typed = new Subject<string>();
  private readonly reload = new Subject<void>();

  private readonly query = computed(() => ({
    search: this.search(),
    page: this.pageIndex() + 1,
    pageSize: this.pageSize(),
  }));

  constructor() {
    this.typed
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((text) => {
        this.pageIndex.set(0);
        this.search.set(text.trim());
      });

    combineLatest([toObservable(this.query), this.reload.pipe(startWith(undefined))])
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.failed.set(false);
        }),
        switchMap(([query]) =>
          this.api.searchCustomers(query).pipe(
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
        // The last customer of the last page was deleted or merged.
        if (result && result.items.length === 0 && result.total > 0) {
          this.pageIndex.set(Math.ceil(result.total / this.pageSize()) - 1);
        }
      });
  }

  protected onPage(event: PageEvent): void {
    this.pageSize.set(event.pageSize);
    this.pageIndex.set(event.pageIndex);
  }

  protected retry(): void {
    this.reload.next();
  }

  protected create(): void {
    this.openName(null).subscribe(() => {
      this.notifications.info('Cliente creado.');
      this.reload.next();
    });
  }

  protected rename(customer: Customer): void {
    this.openName(customer).subscribe((saved) => {
      this.notifications.info(
        saved.id === customer.id
          ? 'Cliente renombrado.'
          : `Los clientes se unieron en «${saved.name}».`,
      );
      this.reload.next();
    });
  }

  protected delete(customer: Customer): void {
    confirm(this.dialog, {
      title: 'Eliminar cliente',
      message: `Se eliminará el cliente ${customer.name}. No se puede deshacer.`,
      confirmLabel: 'Eliminar',
    })
      .pipe(
        filter((confirmed) => confirmed === true),
        switchMap(() => this.api.deleteCustomer(customer.id)),
      )
      .subscribe({
        next: () => {
          this.notifications.info('Cliente eliminado.');
          this.reload.next();
        },
        error: (error: unknown) => {
          this.notifications.error(problemMessage(error, 'No se pudo eliminar el cliente.'));
          this.reload.next();
        },
      });
  }

  private openName(customer: Customer | null) {
    return this.dialog
      .open<CustomerNameDialog, CustomerNameData, Customer>(CustomerNameDialog, {
        data: { customer },
      })
      .afterClosed()
      .pipe(filter((saved) => saved !== undefined));
  }
}
