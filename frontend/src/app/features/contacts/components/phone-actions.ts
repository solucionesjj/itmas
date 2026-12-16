import { Component, booleanAttribute, computed, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ContactClipboard } from '../data/contact-clipboard';
import { telHref } from '../data/contact-format';
import { Phone } from '../data/contacts.models';

/** A phone with its buttons to copy it as it is written and to call it (SPEC-0013 RF-7, RF-8). */
@Component({
  selector: 'app-phone-actions',
  imports: [MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <span class="datum">{{ phone().number }}</span>
    <span class="buttons">
      <button
        mat-icon-button
        type="button"
        matTooltip="Copiar el teléfono"
        [attr.aria-label]="'Copiar el ' + kind() + ' de ' + person()"
        (click)="copy()"
      >
        <mat-icon>content_copy</mat-icon>
      </button>
      <a
        mat-icon-button
        matTooltip="Llamar"
        [href]="href()"
        [attr.aria-label]="'Llamar ' + (secondary() ? 'al ' + kind() + ' de ' : 'a ') + person()"
      >
        <mat-icon>call</mat-icon>
      </a>
    </span>
  `,
  styleUrl: './datum-actions.scss',
})
export class PhoneActions {
  private readonly clipboard = inject(ContactClipboard);

  readonly phone = input.required<Phone>();
  /** The name of the contact, for the accessible names of the buttons (RNF-3). */
  readonly person = input.required<string>();
  /** Tells the two phones apart when both are shown. */
  readonly secondary = input(false, { transform: booleanAttribute });

  protected readonly href = computed(() => telHref(this.phone()));
  protected readonly kind = computed(() => (this.secondary() ? 'teléfono secundario' : 'teléfono'));

  protected copy(): void {
    this.clipboard.copy(this.phone().number, 'Teléfono copiado');
  }
}
