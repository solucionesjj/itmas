import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { EmailAction } from '../components/email-action';
import { PhoneActions } from '../components/phone-actions';
import { Contact } from '../data/contacts.models';

export interface ContactDetailData {
  readonly contact: Contact;
}

/** Every datum of a contact, with the buttons to copy and call (SPEC-0013 RF-5, RF-9). */
@Component({
  selector: 'app-contact-detail-dialog',
  imports: [EmailAction, MatButtonModule, MatDialogModule, PhoneActions],
  template: `
    <h2 mat-dialog-title>{{ contact.name }}</h2>
    <mat-dialog-content>
      <dl>
        <dt>Cliente</dt>
        <dd>{{ contact.customerName }}</dd>
        <dt>Cargo</dt>
        <dd>{{ contact.position ?? '—' }}</dd>
        <dt>Área</dt>
        <dd>{{ contact.area ?? '—' }}</dd>
        <dt>Correo electrónico</dt>
        <dd>
          @if (contact.email; as email) {
            <app-email-action [email]="email" [person]="contact.name" />
          } @else {
            —
          }
        </dd>
        <dt>Teléfono principal</dt>
        <dd>
          @if (contact.primaryPhone; as phone) {
            <app-phone-actions [phone]="phone" [person]="contact.name" />
          } @else {
            —
          }
        </dd>
        <dt>Teléfono secundario</dt>
        <dd>
          @if (contact.secondaryPhone; as phone) {
            <app-phone-actions [phone]="phone" [person]="contact.name" secondary />
          } @else {
            —
          }
        </dd>
        <dt>WhatsApp</dt>
        <dd>{{ contact.whatsApp ?? '—' }}</dd>
        <dt>Notas</dt>
        <dd class="notes">{{ contact.notes ?? '—' }}</dd>
      </dl>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Cerrar</button>
    </mat-dialog-actions>
  `,
  styles: `
    dl {
      display: grid;
      grid-template-columns: minmax(100px, auto) minmax(0, 1fr);
      align-items: center;
      gap: 8px 16px;
      margin: 0;
      min-width: min(480px, 70vw);
    }
    dt {
      font: var(--mat-sys-label-large);
      color: var(--mat-sys-on-surface-variant);
    }
    dd {
      margin: 0;
      font: var(--mat-sys-body-medium);
      overflow-wrap: anywhere;
    }
    .notes {
      white-space: pre-wrap;
    }
    @media (max-width: 599px) {
      dl {
        grid-template-columns: minmax(0, 1fr);
        row-gap: 0;
      }
      dd {
        margin-bottom: 12px;
      }
    }
  `,
})
export class ContactDetailDialog {
  protected readonly contact = inject<ContactDetailData>(MAT_DIALOG_DATA).contact;
}
