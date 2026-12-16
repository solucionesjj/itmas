import { Component, booleanAttribute, effect, inject, input, model, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Subject, catchError, debounceTime, map, of, switchMap } from 'rxjs';
import { ApiError } from '../../../core/models/api-error';
import { problemMessage } from '../../../core/models/problem-message';
import { matchKey } from '../data/contact-format';
import { ContactsApi } from '../data/contacts-api';
import { Customer, LIMITS, Paged } from '../data/contacts.models';

const PAGE_SIZE = 20;

/** The choice of creating the customer that was typed. */
interface NewCustomer {
  readonly newName: string;
}

type Choice = Customer | NewCustomer;

/**
 * Customer of a filter or of a form (SPEC-0013 §11): an autocomplete that searches in the server. The value is only a customer
 * that exists: while the text is another one there is no customer, so a form never saves one that is not the one it shows.
 */
@Component({
  selector: 'app-customer-field',
  imports: [
    MatAutocompleteModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    ReactiveFormsModule,
  ],
  template: `
    <mat-form-field appearance="outline">
      <mat-label>{{ label() }}</mat-label>
      <input
        matInput
        type="text"
        autocomplete="off"
        [attr.maxlength]="maxLength"
        [formControl]="text"
        [required]="required()"
        [matAutocomplete]="auto"
        (focus)="onFocus()"
        (blur)="onBlur(auto.isOpen)"
      />
      @if (text.value) {
        <button
          mat-icon-button
          matSuffix
          type="button"
          aria-label="Quitar el cliente"
          (click)="clear()"
        >
          <mat-icon>close</mat-icon>
        </button>
      }
      <mat-autocomplete
        #auto="matAutocomplete"
        [displayWith]="nameOf"
        (optionSelected)="onChoose($event.option.value)"
        (closed)="settle()"
      >
        @for (option of found()?.items; track option.id) {
          <mat-option [value]="option">{{ option.name }}</mat-option>
        }
        @if (failed()) {
          <mat-option disabled>No se pudieron buscar los clientes. Inténtalo de nuevo.</mat-option>
        }
        @if (found(); as page) {
          @if (page.total > page.items.length) {
            <mat-option disabled>Hay más clientes. Sigue escribiendo para encontrarlos.</mat-option>
          } @else if (page.items.length === 0 && !newName()) {
            <mat-option disabled>Ningún cliente coincide.</mat-option>
          }
        }
        @if (newName(); as name) {
          <mat-option [value]="{ newName: name }">Crear el cliente «{{ name }}»</mat-option>
        }
      </mat-autocomplete>
      @if (text.errors; as errors) {
        <mat-error>{{ errors['problem'] ?? 'Elige un cliente de la lista.' }}</mat-error>
      }
    </mat-form-field>
  `,
  styles: `
    :host {
      display: block;
    }
    mat-form-field {
      width: 100%;
    }
  `,
})
export class CustomerField {
  private readonly api = inject(ContactsApi);

  readonly customer = model<Customer | null>(null);
  readonly label = input('Cliente');
  /** Offers to create the customer that does not exist (RF-11). */
  readonly allowCreate = input(false, { transform: booleanAttribute });
  readonly required = input(false, { transform: booleanAttribute });

  protected readonly maxLength = LIMITS.customer;
  protected readonly text = new FormControl<string | Choice>('', { nonNullable: true });
  protected readonly found = signal<Paged<Customer> | null>(null);
  protected readonly failed = signal(false);
  /** The name that can be created: the one typed, once the server has answered that it does not exist. */
  protected readonly newName = signal<string | null>(null);
  private readonly typed = new Subject<string>();

  constructor() {
    this.typed
      .pipe(
        debounceTime(300),
        switchMap((search) =>
          this.api.searchCustomers({ search, page: 1, pageSize: PAGE_SIZE }).pipe(
            map((page) => ({ search, page })),
            catchError(() => of({ search, page: null })),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe(({ search, page }) => {
        this.found.set(page);
        this.failed.set(page === null);
        const exists = page?.items.some((item) => matchKey(item.name) === matchKey(search));
        this.newName.set(this.allowCreate() && search && page && !exists ? search : null);
      });

    this.text.valueChanges.pipe(takeUntilDestroyed()).subscribe((value) => {
      if (typeof value === 'string') {
        this.customer.set(null);
        this.newName.set(null);
        this.typed.next(value.trim());
      }
    });

    // What is set from outside: the customer of a form that opens, or a filter that is cleaned.
    effect(() => {
      const customer = this.customer();
      const shown = this.text.value;
      if (customer ? shown !== customer : typeof shown !== 'string') {
        this.text.setValue(customer ?? '', { emitEvent: false });
        this.found.set(null);
      }
    });
  }

  /** Shows the error when a customer is required and there is none. Returns whether the field is valid. */
  validate(): boolean {
    const valid = !this.required() || this.customer() !== null;
    this.text.setErrors(valid ? null : { required: true });
    this.text.markAsTouched();
    return valid;
  }

  protected nameOf(value: string | Choice | null): string {
    return !value || typeof value === 'string'
      ? (value ?? '')
      : 'newName' in value
        ? value.newName
        : value.name;
  }

  protected onFocus(): void {
    if (this.found() === null) {
      this.typed.next(typeof this.text.value === 'string' ? this.text.value.trim() : '');
    }
  }

  protected onBlur(listIsOpen: boolean): void {
    if (!listIsOpen) {
      this.settle();
    }
  }

  protected onChoose(choice: Choice): void {
    if ('newName' in choice) {
      this.create(choice.newName);
    } else {
      this.customer.set(choice);
    }
  }

  /** On leaving the field: a name written in full is chosen, and any other text of a filter is forgotten. */
  protected settle(): void {
    const value = this.text.value;
    if (typeof value !== 'string' || !value.trim()) {
      return;
    }

    const exact = this.found()?.items.find((item) => matchKey(item.name) === matchKey(value));
    if (exact) {
      this.customer.set(exact);
    } else if (!this.required()) {
      this.clear();
    }
  }

  protected clear(): void {
    this.text.setValue('');
    this.customer.set(null);
  }

  private create(name: string): void {
    this.newName.set(null);
    this.api
      .createCustomer(name)
      .pipe(
        catchError((error: unknown) => {
          // Somebody created it first, or it was not among the ones shown: it is the one the person wants.
          if (error instanceof ApiError && error.status === 409) {
            return this.api
              .searchCustomers({ name, page: 1, pageSize: 1 })
              .pipe(map((page) => page.items[0] ?? null));
          }
          this.text.setValue(name, { emitEvent: false });
          this.text.setErrors({ problem: problemMessage(error, 'No se pudo crear el cliente.') });
          this.text.markAsTouched();
          return of(null);
        }),
      )
      .subscribe((customer) => {
        if (customer) {
          this.customer.set(customer);
        }
      });
  }
}
