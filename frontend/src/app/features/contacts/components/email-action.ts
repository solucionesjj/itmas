import { Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ContactClipboard } from '../data/contact-clipboard';
import { outlookAddress } from '../data/contact-format';

/** An email with its button to copy it with the name of the person, ready for Outlook (SPEC-0013 RF-6). */
@Component({
  selector: 'app-email-action',
  imports: [MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <span class="datum">{{ email() }}</span>
    <span class="buttons">
      <button
        mat-icon-button
        type="button"
        matTooltip="Copiar el correo"
        [attr.aria-label]="'Copiar el correo de ' + person()"
        (click)="copy()"
      >
        <mat-icon>content_copy</mat-icon>
      </button>
    </span>
  `,
  styleUrl: './datum-actions.scss',
})
export class EmailAction {
  private readonly clipboard = inject(ContactClipboard);

  readonly email = input.required<string>();
  readonly person = input.required<string>();

  protected copy(): void {
    this.clipboard.copy(outlookAddress(this.person(), this.email()), 'Correo copiado');
  }
}
