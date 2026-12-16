import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { catchError, map, of } from 'rxjs';
import { problemMessage } from '../../../core/models/problem-message';
import { CustomerField } from '../components/customer-field';
import { matchKey } from '../data/contact-format';
import { ContactsApi } from '../data/contacts-api';
import { Contact, ContactInput, Customer, LIMITS } from '../data/contacts.models';

export interface ContactFormData {
  /** The contact to edit, or `null` to create one. */
  readonly contact: Contact | null;
  /** The version of the contact to edit. */
  readonly etag: string;
  /** The customer that a new contact begins with. */
  readonly customer: Customer | null;
}

const text = (value: string | null | undefined, maxLength: number) =>
  new FormControl(value ?? '', {
    nonNullable: true,
    validators: [Validators.maxLength(maxLength)],
  });

const orNull = (value: string) => value.trim() || null;

/**
 * Creates or edits a contact (SPEC-0013 RF-11). The dialog saves by itself, so an error of the API (a repeated name, a phone that
 * is not valid, a change of somebody else) shows next to the form without losing what was written.
 */
@Component({
  selector: 'app-contact-form-dialog',
  imports: [
    CustomerField,
    MatAutocompleteModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ data.contact ? 'Editar contacto' : 'Nuevo contacto' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()" novalidate>
      <mat-dialog-content class="content">
        <p class="supporting-text">Solo el cliente y el nombre son obligatorios.</p>
        <app-customer-field [(customer)]="customer" allowCreate required />
        <mat-form-field appearance="outline">
          <mat-label>Nombre</mat-label>
          <input matInput formControlName="name" [attr.maxlength]="limits.name" required />
          @if (form.controls.name.invalid) {
            <mat-error>El nombre es obligatorio.</mat-error>
          }
        </mat-form-field>
        <div class="row">
          <mat-form-field appearance="outline">
            <mat-label>Cargo</mat-label>
            <input matInput formControlName="position" [attr.maxlength]="limits.position" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Área</mat-label>
            <input
              matInput
              formControlName="area"
              autocomplete="off"
              [attr.maxlength]="limits.area"
              [matAutocomplete]="areaList"
            />
            <mat-autocomplete #areaList="matAutocomplete">
              @for (area of suggestedAreas(); track area) {
                <mat-option [value]="area">{{ area }}</mat-option>
              }
            </mat-autocomplete>
          </mat-form-field>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Correo electrónico</mat-label>
          <input matInput type="email" formControlName="email" [attr.maxlength]="limits.email" />
        </mat-form-field>
        <div class="row">
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Teléfono principal</mat-label>
            <input
              matInput
              type="tel"
              formControlName="primaryPhone"
              [attr.maxlength]="limits.phone"
            />
            <mat-hint>Incluye el indicativo del país, por ejemplo +57 300 000 0001.</mat-hint>
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Teléfono secundario</mat-label>
            <input
              matInput
              type="tel"
              formControlName="secondaryPhone"
              [attr.maxlength]="limits.phone"
            />
          </mat-form-field>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>WhatsApp: número o usuario</mat-label>
          <input matInput formControlName="whatsApp" [attr.maxlength]="limits.whatsApp" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Notas</mat-label>
          <textarea
            matInput
            formControlName="notes"
            rows="3"
            [attr.maxlength]="limits.notes"
          ></textarea>
          <mat-hint>No escribas contraseñas ni datos sensibles.</mat-hint>
        </mat-form-field>
        @if (error(); as message) {
          <p class="error" role="alert">{{ message }}</p>
        }
      </mat-dialog-content>
      @if (saving()) {
        <mat-progress-bar mode="indeterminate" aria-label="Guardando el contacto" />
      }
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close [disabled]="saving()">Cancelar</button>
        <button class="itmas-cta" mat-flat-button type="submit" [disabled]="saving()">
          {{ data.contact ? 'Guardar' : 'Crear contacto' }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    .content {
      display: flex;
      flex-direction: column;
      gap: 4px;
      min-width: min(560px, 70vw);
    }
    .supporting-text {
      color: var(--mat-sys-on-surface-variant);
      font: var(--mat-sys-body-medium);
      margin: 0 0 12px;
    }
    .row {
      display: flex;
      flex-wrap: wrap;
      gap: 4px 16px;
    }
    .row mat-form-field {
      flex: 1 1 220px;
    }
    .error {
      color: var(--mat-sys-error);
      font: var(--mat-sys-body-medium);
      margin: 8px 0 0;
    }
  `,
})
export class ContactFormDialog {
  private readonly api = inject(ContactsApi);
  private readonly dialogRef = inject<MatDialogRef<ContactFormDialog, Contact>>(MatDialogRef);
  protected readonly data = inject<ContactFormData>(MAT_DIALOG_DATA);

  protected readonly limits = LIMITS;
  protected readonly customer = signal(initialCustomer(this.data));
  private readonly customerField = viewChild.required(CustomerField);

  protected readonly form = new FormGroup({
    name: new FormControl(this.data.contact?.name ?? '', {
      nonNullable: true,
      validators: [
        Validators.required,
        Validators.pattern(/\S/),
        Validators.maxLength(LIMITS.name),
      ],
    }),
    position: text(this.data.contact?.position, LIMITS.position),
    area: text(this.data.contact?.area, LIMITS.area),
    email: text(this.data.contact?.email, LIMITS.email),
    primaryPhone: text(this.data.contact?.primaryPhone?.number, LIMITS.phone),
    secondaryPhone: text(this.data.contact?.secondaryPhone?.number, LIMITS.phone),
    whatsApp: text(this.data.contact?.whatsApp, LIMITS.whatsApp),
    notes: text(this.data.contact?.notes, LIMITS.notes),
  });

  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  // Suggestions only: without them the area can be written all the same.
  private readonly areas = toSignal(
    this.api.listAreas().pipe(
      map((areas) => areas.items.map((item) => item.name)),
      catchError(() => of([] as string[])),
    ),
    { initialValue: [] as string[] },
  );
  private readonly writtenArea = toSignal(this.form.controls.area.valueChanges, {
    initialValue: this.form.controls.area.value,
  });
  protected readonly suggestedAreas = computed(() => {
    const written = matchKey(this.writtenArea());
    return this.areas().filter((area) => matchKey(area).includes(written));
  });

  protected save(): void {
    if (this.saving()) {
      return;
    }
    const customerIsValid = this.customerField().validate();
    const customer = this.customer();
    if (!customerIsValid || !customer || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    const input: ContactInput = {
      customerId: customer.id,
      name: value.name.trim(),
      position: orNull(value.position),
      area: orNull(value.area),
      email: orNull(value.email),
      primaryPhone: orNull(value.primaryPhone),
      secondaryPhone: orNull(value.secondaryPhone),
      whatsApp: orNull(value.whatsApp),
      notes: orNull(value.notes),
    };

    this.setSaving(true);
    this.error.set(null);
    const { contact, etag } = this.data;
    const request = contact
      ? this.api.updateContact(contact.id, etag, input)
      : this.api.createContact(input);
    request.subscribe({
      next: (saved) => this.dialogRef.close(saved),
      error: (error: unknown) => {
        this.setSaving(false);
        this.error.set(problemMessage(error, 'No se pudo guardar el contacto.'));
      },
    });
  }

  /** While it saves, neither Escape nor a click outside closes the dialog: the answer would be lost. */
  private setSaving(saving: boolean): void {
    this.saving.set(saving);
    this.dialogRef.disableClose = saving;
  }
}

/** The customer of the contact that is edited (its name is enough to show it), or the one that was filtered. */
function initialCustomer({ contact, customer }: ContactFormData): Customer | null {
  return contact
    ? { id: contact.customerId, name: contact.customerName, contactCount: 0, revision: 0 }
    : customer;
}
