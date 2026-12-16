import { outlookAddress, telHref } from './contact-format';

describe('Contact formats (SPEC-0013 RF-6 to RF-8)', () => {
  it.each([
    ['Ana Ruiz', 'Ana Ruiz <ana@a.example>'],
    ['Ruiz, Ana', '"Ruiz, Ana" <ana@a.example>'],
    ['Ana Ruiz (Contabilidad)', '"Ana Ruiz (Contabilidad)" <ana@a.example>'],
    ['Ana "La Jefa" \\ Ruiz', '"Ana \\"La Jefa\\" \\\\ Ruiz" <ana@a.example>'],
    ['Dr. Mora', '"Dr. Mora" <ana@a.example>'],
    ['Soporte; turno <noche> [1]: @', '"Soporte; turno <noche> [1]: @" <ana@a.example>'],
    ['María Ñáñez-O’Brien', 'María Ñáñez-O’Brien <ana@a.example>'],
  ])('CA-4: formats %s for Outlook', (name, expected) =>
    expect(outlookAddress(name, 'ana@a.example')).toBe(expected),
  );

  it('CA-5: calls the number to dial, not the written one', () => {
    expect(telHref({ number: '+57 (300) 000-0001 ext. 12', dial: '+573000000001' })).toBe(
      'tel:+573000000001',
    );
  });
});
