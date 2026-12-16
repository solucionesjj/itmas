import { Clipboard } from '@angular/cdk/clipboard';
import { Injectable, inject } from '@angular/core';
import { NotificationService } from '../../../core/services/notification-service';

/** Copies a datum and tells the result, also to screen readers (SPEC-0013 RF-10, RNF-3). */
@Injectable({ providedIn: 'root' })
export class ContactClipboard {
  private readonly clipboard = inject(Clipboard);
  private readonly notifications = inject(NotificationService);

  copy(text: string, done: string): void {
    if (this.clipboard.copy(text)) {
      this.notifications.info(done);
    } else {
      this.notifications.error('No se pudo copiar. Selecciona el texto y cópialo a mano.');
    }
  }
}
