import { Clipboard } from '@angular/cdk/clipboard';
import { TestBed } from '@angular/core/testing';
import { NotificationService } from '../../../core/services/notification-service';
import { EmailAction } from './email-action';
import { PhoneActions } from './phone-actions';

describe('Copy and call (SPEC-0013 RF-6 to RF-10)', () => {
  const clipboard = { copy: vi.fn() };
  const notifications = { info: vi.fn(), error: vi.fn() };

  beforeEach(() => {
    clipboard.copy.mockReset().mockReturnValue(true);
    notifications.info.mockReset();
    notifications.error.mockReset();
    TestBed.configureTestingModule({
      providers: [
        { provide: Clipboard, useValue: clipboard },
        { provide: NotificationService, useValue: notifications },
      ],
    });
  });

  const phone = { number: '+57 (300) 000-0001 ext. 12', dial: '+573000000001' };

  const renderPhone = (secondary = false) => {
    const fixture = TestBed.createComponent(PhoneActions);
    fixture.componentRef.setInput('phone', phone);
    fixture.componentRef.setInput('person', 'Ana Ruiz');
    fixture.componentRef.setInput('secondary', secondary);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  const labels = (element: HTMLElement) =>
    [...element.querySelectorAll('a, button')].map((action) => action.getAttribute('aria-label'));

  it('CA-5: calls with tel: and copies the original text', () => {
    const element = renderPhone();

    expect(element.querySelector('a')!.getAttribute('href')).toBe('tel:+573000000001');
    expect(element.textContent).toContain('+57 (300) 000-0001 ext. 12');
    element.querySelector('button')!.click();

    expect(clipboard.copy).toHaveBeenCalledWith('+57 (300) 000-0001 ext. 12');
    expect(notifications.info).toHaveBeenCalledWith('Teléfono copiado');
  });

  it('RNF-3: every icon button names the action and the person', () => {
    expect(labels(renderPhone())).toEqual(['Copiar el teléfono de Ana Ruiz', 'Llamar a Ana Ruiz']);
    expect(labels(renderPhone(true))).toEqual([
      'Copiar el teléfono secundario de Ana Ruiz',
      'Llamar al teléfono secundario de Ana Ruiz',
    ]);
  });

  it('CA-4: copies the email with the name, as Outlook takes it', () => {
    const fixture = TestBed.createComponent(EmailAction);
    fixture.componentRef.setInput('email', 'ana@a.example');
    fixture.componentRef.setInput('person', 'Ruiz, Ana');
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(labels(element)).toEqual(['Copiar el correo de Ruiz, Ana']);
    element.querySelector('button')!.click();

    expect(clipboard.copy).toHaveBeenCalledWith('"Ruiz, Ana" <ana@a.example>');
    expect(notifications.info).toHaveBeenCalledWith('Correo copiado');
  });

  it('RF-10: tells when the browser does not allow copying', () => {
    clipboard.copy.mockReturnValue(false);

    renderPhone().querySelector('button')!.click();

    expect(notifications.info).not.toHaveBeenCalled();
    expect(notifications.error).toHaveBeenCalledWith(
      'No se pudo copiar. Selecciona el texto y cópialo a mano.',
    );
  });
});
