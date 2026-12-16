import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { problemMessage } from '../../../core/models/problem-message';
import { ContactsApi, etagOf } from '../data/contacts-api';
import { Customer, CustomerMerge } from '../data/contacts.models';

export interface MergeCustomersData {
  /** The customer that disappears. */
  readonly source: Customer;
  readonly target: Customer;
  /** What the API answered that would happen. */
  readonly preview: CustomerMerge;
}

/**
 * Merges two repeated customers after showing what will happen (SPEC-0013 §8.2b, RN-15). When both have a contact with the same
 * name it only says which ones: ITMas does not choose what data to keep. Closes with `true` when they were merged.
 */
@Component({
  selector: 'app-merge-customers-dialog',
  imports: [MatButtonModule, MatDialogModule, MatProgressBarModule],
  template: `
    <h2 mat-dialog-title>Ya existe el cliente «{{ data.target.name }}»</h2>
    <mat-dialog-content>
      @if (blocked) {
        <p>
          «{{ data.source.name }}» no se puede unir a «{{ data.target.name }}» porque los dos tienen
          estos contactos:
        </p>
        <ul>
          @for (name of data.preview.conflictingContacts; track name) {
            <li>{{ name }}</li>
          }
        </ul>
        <p>Elimina o cambia el nombre de uno de cada pareja y vuelve a intentarlo.</p>
      } @else {
        <p>{{ consequence() }} No se puede deshacer.</p>
      }
      @if (error(); as message) {
        <p class="error" role="alert">{{ message }}</p>
      }
    </mat-dialog-content>
    @if (saving()) {
      <mat-progress-bar mode="indeterminate" aria-label="Uniendo los clientes" />
    }
    <mat-dialog-actions align="end">
      @if (blocked) {
        <button mat-button type="button" mat-dialog-close>Cerrar</button>
      } @else {
        <button mat-button type="button" mat-dialog-close [disabled]="saving()">Cancelar</button>
        <button
          class="itmas-cta"
          mat-flat-button
          type="button"
          [disabled]="saving()"
          (click)="merge()"
        >
          Unir clientes
        </button>
      }
    </mat-dialog-actions>
  `,
  styles: `
    p,
    li {
      overflow-wrap: anywhere;
    }
    .error {
      color: var(--mat-sys-error);
      font: var(--mat-sys-body-medium);
    }
  `,
})
export class MergeCustomersDialog {
  private readonly api = inject(ContactsApi);
  private readonly dialogRef = inject<MatDialogRef<MergeCustomersDialog, boolean>>(MatDialogRef);
  protected readonly data = inject<MergeCustomersData>(MAT_DIALOG_DATA);

  protected readonly blocked = this.data.preview.conflictingContacts.length > 0;
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly consequence = computed(() => {
    const { source, target, preview } = this.data;
    const [from, to] = [`«${source.name}»`, `«${target.name}»`];
    switch (preview.movedContacts) {
      case 0:
        return `${from} no tiene contactos y se eliminará.`;
      case 1:
        return `El contacto de ${from} pasará a ${to} y ${from} se eliminará.`;
      default:
        return `Los ${preview.movedContacts} contactos de ${from} pasarán a ${to} y ${from} se eliminará.`;
    }
  });

  protected merge(): void {
    if (this.saving()) {
      return;
    }
    this.setSaving(true);
    this.error.set(null);
    const { source, target } = this.data;
    this.api.mergeCustomers(source.id, etagOf(source.revision), target.id, false).subscribe({
      next: () => this.dialogRef.close(true),
      error: (error: unknown) => {
        this.setSaving(false);
        this.error.set(problemMessage(error, 'No se pudieron unir los clientes.'));
      },
    });
  }

  /** While it saves, neither Escape nor a click outside closes the dialog: the answer would be lost. */
  private setSaving(saving: boolean): void {
    this.saving.set(saving);
    this.dialogRef.disableClose = saving;
  }
}
