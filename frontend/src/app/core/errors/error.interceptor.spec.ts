import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { NotificationService } from '../notifications/notification.service';
import { ApiError } from './api-error';
import { errorInterceptor } from './error.interceptor';

describe('errorInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let notifications: NotificationService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    notifications = TestBed.inject(NotificationService);
  });

  afterEach(() => httpMock.verify());

  async function fail(status: number, body: string | object, statusText = 'Error'): Promise<ApiError> {
    const result = firstValueFrom(http.get('/api/x'));
    httpMock.expectOne('/api/x').flush(body, { status, statusText });
    try {
      await result;
    } catch (e) {
      return e as ApiError;
    }
    throw new Error('expected failure');
  }

  it('maps a 409 ProblemDetails to ApiError with ruleId and does not show a global toast', async () => {
    const error = await fail(409, {
      type: 'https://tms/rules/VEHICLE_CAPACITY',
      title: 'Business rule violation',
      status: 409,
      detail: 'Cargo weight exceeds vehicle capacity.',
      ruleId: 'VEHICLE_CAPACITY',
      traceId: 'abc',
    });

    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(409);
    expect(error.ruleId).toBe('VEHICLE_CAPACITY');
    expect(error.detail).toBe('Cargo weight exceeds vehicle capacity.');
    expect(error.summary).toBe('Cargo weight exceeds vehicle capacity. (VEHICLE_CAPACITY)');
    expect(error.traceId).toBe('abc');
    expect(notifications.notifications()).toHaveLength(0);
  });

  it('maps validation errors (400) including field errors', async () => {
    const error = await fail(400, {
      title: 'One or more validation errors occurred.',
      status: 400,
      ruleId: 'DELIVERY_AFTER_PICKUP',
      errors: { PlannedDeliveryDate: ['Delivery must be after pickup.'] },
    });

    expect(error.isValidation).toBe(true);
    expect(error.ruleId).toBe('DELIVERY_AFTER_PICKUP');
    expect(error.fieldMessages).toEqual(['PlannedDeliveryDate: Delivery must be after pickup.']);
  });

  it('shows a global error toast for 5xx responses', async () => {
    const error = await fail(500, { title: 'Server error', status: 500, detail: 'Unexpected failure.' });

    expect(error.status).toBe(500);
    const toasts = notifications.notifications();
    expect(toasts).toHaveLength(1);
    expect(toasts[0].kind).toBe('error');
    expect(toasts[0].message).toBe('Unexpected failure.');
  });

  it('shows a global toast for network errors (status 0)', async () => {
    const result = firstValueFrom(http.get('/api/x'));
    httpMock.expectOne('/api/x').error(new ProgressEvent('error'), { status: 0 });
    await expect(result).rejects.toMatchObject({ status: 0, title: 'Network error' });
    expect(notifications.notifications()[0].title).toBe('Network error');
  });

  it('handles non-ProblemDetails bodies', async () => {
    const error = await fail(404, 'Not here', 'Not Found');
    expect(error.title).toBe('Not found');
    expect(error.detail).toBe('Not here');
    expect(error.ruleId).toBeNull();
  });
});

