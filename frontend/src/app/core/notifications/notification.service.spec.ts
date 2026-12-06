import { TestBed } from '@angular/core/testing';
import { ApiError } from '../errors/api-error';
import { NotificationService } from './notification.service';

describe('NotificationService', () => {
  let service: NotificationService;

  beforeEach(() => {
    vi.useFakeTimers();
    service = TestBed.inject(NotificationService);
  });

  afterEach(() => vi.useRealTimers());

  it('adds and dismisses notifications', () => {
    const id = service.success('Saved', 'Order saved');
    service.info('Info');
    expect(service.notifications().map((n) => n.kind)).toEqual(['success', 'info']);

    service.dismiss(id);
    expect(service.notifications().map((n) => n.title)).toEqual(['Info']);
  });

  it('auto-dismisses notifications after a timeout', () => {
    service.success('Saved');
    expect(service.notifications()).toHaveLength(1);
    vi.advanceTimersByTime(10_000);
    expect(service.notifications()).toHaveLength(0);
  });

  it('creates error toasts from ApiError including the rule id', () => {
    service.fromError(new ApiError(409, 'Conflict', 'Order is not Approved.', 'ASSIGN_ONLY_APPROVED'), 'Assignment failed');
    const [toast] = service.notifications();
    expect(toast.kind).toBe('error');
    expect(toast.title).toBe('Assignment failed');
    expect(toast.message).toBe('Order is not Approved. (ASSIGN_ONLY_APPROVED)');
  });
});
