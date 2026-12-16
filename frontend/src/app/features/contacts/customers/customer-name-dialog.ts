import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialog,
  MatDialogActions,
  MatDialogClose,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, catchError, map, of, switchMap, throwError } from 'rxjs';
import { ApiError } from '../../../core/models/api-error';
import { problemMessage } from '../../../core/models/problem-message';
import { ContactsApi, etagOf } from '../data/contacts-api';
import { Customer, LIMITS } from '../data/contacts.models';
import { MergeCustomersData, MergeCustomersDialog } from './merge-customers-dialog';

export interface CustomerNameData {
  /** The customer to rename, or `null` to create one. */
  readonly customer: Customer | null;
}

/**
 * Creates or renames a customer (SPEC-0013 RF-14). Renaming it to the name of another one offers to merge them (RF-14b): then it
 * closes with the customer that stays.
 */
@Component({
  selector: 'app-customer-name-dialog',
  imports: [
    MatButtonModule,
    MatDialogActions,
    MatDialogClose,
    MatDialogContent,
    MatDialogTitle,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ data.customer ? 'Renombrar cliente' : 'Nuevo cliente' }}</h2>
    <form (submit)="$event.preventDefault(); save()" novalidate>
      <mat-dialog-content class="content">
        <mat-form-field appearance="outline">
          <mat-label>Nombre</mat-label>
          <input
            matInput
            [formControl]="name"
            [attr.maxlength]="maxLength"
            required
            cdkFocusInitial
          />
          @if (name.invalid) {
            <mat-error>El nombre es obligatorio.</mat-error>
          }
        </mat-form-field>
        @if (error(); as message) {
          <p class="error" role="alert">{{ message }}</p>
        }
      </mat-dialog-content>
      @if (saving()) {
        <mat-progress-bar mode="indeterminate" aria-label="Guardando el cliente" />
      }
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close [disabled]="saving()">Cancelar</button>
        <button class="itmas-cta" mat-flat-button type="submit" [disabled]="saving()">
          {{ data.customer ? 'Guardar' : 'Crear cliente' }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    .content {
      display: flex;
      flex-direction: column;
      min-width: min(420px, 70vw);
    }
    mat-form-field {
      padding-top: 8px;
    }
    .error {
      color: var(--mat-sys-error);
      font: var(--mat-sys-body-medium);
      margin: 0;
    }
  `,
})
export class CustomerNameDialog {
  private readonly api = inject(ContactsApi);
  private readonly dialog = inject(MatDialog);
  private readonly dialogRef = inject<MatDialogRef<CustomerNameDialog, Customer>>(MatDialogRef);
  protected readonly data = inject<CustomerNameData>(MAT_DIALOG_DATA);

  protected readonly maxLength = LIMITS.customer;
  protected readonly name = new FormControl(this.data.customer?.name ?? '', {
    nonNullable: true,
    validators: [
      Validators.required,
      Validators.pattern(/\S/),
      Validators.maxLength(LIMITS.customer),
    ],
  });
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected save(): void {
    if (this.saving()) {
      return;
    }
    if (this.name.invalid) {
      this.name.markAsTouched();
      return;
    }

    const name = this.name.value.trim();
    const customer = this.data.customer;
    this.setSaving(true);
    this.error.set(null);
    const request = customer ? this.rename(customer, name) : this.api.createCustomer(name);
    request.subscribe({
      next: (saved) => this.dialogRef.close(saved),
      error: (error: unknown) => {
        this.setSaving(false);
        this.error.set(problemMessage(error, 'No se pudo guardar el cliente.'));
      },
    });
  }

  private rename(customer: Customer, name: string): Observable<Customer> {
    return this.api
      .renameCustomer(customer.id, etagOf(customer.revision), name)
      .pipe(
        catchError((error: unknown) =>
          error instanceof ApiError && error.status === 409
            ? this.offerToMerge(customer, name, error)
            : throwError(() => error),
        ),
      );
  }

  /** The customer that stays, or the error received when there is nobody to merge with or the person does not want to. */
  private offerToMerge(source: Customer, name: string, error: ApiError): Observable<Customer> {
    return this.api.searchCustomers({ name, page: 1, pageSize: 1 }).pipe(
      switchMap(({ items: [target] }) => {
        if (!target || target.id === source.id) {
          return throwError(() => error);
        }
        return this.api.mergeCustomers(source.id, etagOf(source.revision), target.id, true).pipe(
          switchMap((preview) =>
            this.dialog
              .open<MergeCustomersDialog, MergeCustomersData, boolean>(MergeCustomersDialog, {
                data: { source, target, preview },
              })
              .afterClosed()
              .pipe(map((merged) => (merged ? preview.target : null))),
          ),
        );
      }),
      switchMap((merged) => (merged ? of(merged) : throwError(() => error))),
    );
  }

  /** While it saves, neither Escape nor a click outside closes the dialog: the answer would be lost. */
  private setSaving(saving: boolean): void {
    this.saving.set(saving);
    this.dialogRef.disableClose = saving;
  }
}
