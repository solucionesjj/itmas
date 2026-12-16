import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { contactOf } from '../data/contacts-fixtures';
import { Contact } from '../data/contacts.models';
import { ContactDetailDialog } from './contact-detail-dialog';

describe('ContactDetailDialog (SPEC-0013 RF-5, RF-9)', () => {
  const render = (contact: Contact) => {
    TestBed.configureTestingModule({
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: { contact } },
        { provide: MatDialogRef, useValue: { close: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(ContactDetailDialog);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  const text = (node: Element | null) => node?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const data = (element: HTMLElement) =>
    [...element.querySelectorAll('dt')].map((term) => [text(term), text(term.nextElementSibling)]);

  it('RF-5: shows every datum of the contact', () => {
    const element = render(
      contactOf({
        secondaryPhone: { number: '601 22', dial: '60122' },
        whatsApp: '@ana',
        notes: 'Primera línea\nSegunda línea',
      }),
    );

    expect(text(element.querySelector('h2'))).toBe('Ana Ruiz');
    const shown = data(element);
    expect(shown.map(([term]) => term)).toEqual([
      'Cliente',
      'Cargo',
      'Área',
      'Correo electrónico',
      'Teléfono principal',
      'Teléfono secundario',
      'WhatsApp',
      'Notas',
    ]);
    expect(shown[0][1]).toBe('Cliente A');
    expect(shown[4][1]).toContain('300 000 0001');
    expect(shown[5][1]).toContain('601 22');
    expect(shown[6][1]).toBe('@ana');
    expect(shown[7][1]).toContain('Segunda línea');
    expect(
      [...element.querySelectorAll('dd [aria-label]')].map((node) =>
        node.getAttribute('aria-label'),
      ),
    ).toEqual([
      'Copiar el correo de Ana Ruiz',
      'Copiar el teléfono de Ana Ruiz',
      'Llamar a Ana Ruiz',
      'Copiar el teléfono secundario de Ana Ruiz',
      'Llamar al teléfono secundario de Ana Ruiz',
    ]);
  });

  it('CA-6: says what is missing, without its buttons', () => {
    const element = render(
      contactOf({ position: null, area: null, email: null, primaryPhone: null }),
    );

    expect(
      data(element)
        .slice(1)
        .map(([, datum]) => datum),
    ).toEqual(Array(7).fill('—'));
    expect(element.querySelector('dd [aria-label]')).toBeNull();
  });
});
