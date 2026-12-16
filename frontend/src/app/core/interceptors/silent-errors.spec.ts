import { HttpClient, HttpContext, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NotificationService } from '../services/notification-service';
import { httpErrorInterceptor, SILENT_ERRORS } from './http-error-interceptor';

describe('httpErrorInterceptor silent requests (SPEC-0012 RNF-3)', () => {
  it('does not notify a failure of a silent request, and does of a normal one', () => {
    const error = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([httpErrorInterceptor])),
        provideHttpClientTesting(),
        { provide: NotificationService, useValue: { error } },
      ],
    });
    const http = TestBed.inject(HttpClient);
    const controller = TestBed.inject(HttpTestingController);

    http
      .get('/a', { context: new HttpContext().set(SILENT_ERRORS, true) })
      .subscribe({ error: () => undefined });
    controller.expectOne('/a').flush(null, { status: 500, statusText: 'x' });
    expect(error).not.toHaveBeenCalled();

    http.get('/b').subscribe({ error: () => undefined });
    controller.expectOne('/b').flush(null, { status: 500, statusText: 'x' });
    expect(error).toHaveBeenCalledTimes(1);
  });
});
