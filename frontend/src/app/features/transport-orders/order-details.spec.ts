import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TransportOrderStatus } from '../../core/models';
import { NotificationService } from '../../core/notifications/notification.service';
import { testProviders } from '../../testing';
import { makeOrder } from '../../testing-data';
import { OrderDetails } from './order-details';

describe('OrderDetails', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [OrderDetails], providers: testProviders() });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  async function render(status: TransportOrderStatus) {
    const fixture = TestBed.createComponent(OrderDetails);
    fixture.componentRef.setInput('id', '1');
    await fixture.whenStable();
    httpMock.expectOne('/api/transport-orders/1').flush(makeOrder({ status }));
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const actions = Array.from(el.querySelectorAll('[aria-label="Order actions"] .btn')).map((b) =>
      b.textContent?.trim(),
    );
    return { fixture, el, actions };
  }

  it.each<[TransportOrderStatus, string[]]>([
    ['Draft', ['Edit', 'Approve', 'Cancel order']],
    ['Approved', ['Assign vehicle', 'Cancel order']],
    ['Assigned', ['Start shipment', 'Cancel order']],
    ['InTransit', []],
    ['Delivered', ['Settle']],
    ['Settled', []],
    ['Cancelled', []],
  ])('shows actions allowed for %s', async (status, expected) => {
    const { actions } = await render(status);
    expect(actions).toEqual(expected);
  });

  it('approves a draft order and shows a success toast', async () => {
    const { fixture, el } = await render('Draft');
    el.querySelector<HTMLButtonElement>('[aria-label="Order actions"] .btn--primary')!.click();
    httpMock.expectOne('/api/transport-orders/1/approve').flush(makeOrder({ status: 'Approved' }));
    await fixture.whenStable();
    expect(el.querySelector('h1 .badge')?.textContent).toContain('Approved');
    expect(TestBed.inject(NotificationService).notifications()[0].title).toBe('Order approved');
  });

  it('loads available vehicles for the order and assigns the selected one', async () => {
    const { fixture, el } = await render('Approved');
    fixture.componentInstance.openAssign();
    httpMock.expectOne('/api/vehicles/available?transportOrderId=1').flush([
      { id: 7, registrationNumber: 'DW 12345', manufacturer: 'MAN', model: 'TGX', vehicleType: 'HeavyTruck', maxCapacityKg: 24000, status: 'Available', createdAt: '', updatedAt: '' },
    ]);
    await fixture.whenStable();
    el.querySelector<HTMLInputElement>('#vehicle-7')!.click();
    await fixture.whenStable();
    fixture.componentInstance.assign();
    const req = httpMock.expectOne('/api/transport-orders/1/assign-vehicle');
    expect(req.request.body).toEqual({ vehicleId: 7 });
    req.flush(makeOrder({ status: 'Assigned', assignedVehicleId: 7, assignedVehicleRegistration: 'DW 12345' }));
    await fixture.whenStable();
    expect(el.textContent).toContain('DW 12345');
  });

  it('shows a business rule violation from the backend', async () => {
    const { fixture, el } = await render('Assigned');
    fixture.componentInstance.startShipment();
    httpMock.expectOne('/api/transport-orders/1/start-shipment').flush(
      { title: 'Business rule violation', status: 409, detail: 'Vehicle is in maintenance.', ruleId: 'VEHICLE_NOT_IN_SERVICE' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    const alert = el.querySelector('[role="alert"]');
    expect(alert?.textContent).toContain('Vehicle is in maintenance.');
    expect(alert?.textContent).toContain('VEHICLE_NOT_IN_SERVICE');
    expect(TestBed.inject(NotificationService).notifications()[0].message).toContain('VEHICLE_NOT_IN_SERVICE');
  });
});
