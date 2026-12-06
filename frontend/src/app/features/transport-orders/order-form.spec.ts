import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { NotificationService } from '../../core/notifications/notification.service';
import { testProviders } from '../../testing';
import { makeOrder } from '../../testing-data';
import { OrderForm } from './order-form';

describe('OrderForm', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [OrderForm], providers: testProviders() });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  async function create() {
    const fixture = TestBed.createComponent(OrderForm);
    await fixture.whenStable();
    return { fixture, component: fixture.componentInstance, el: fixture.nativeElement as HTMLElement };
  }

  const valid = {
    customerName: 'Nordic Foods',
    origin: 'Wrocław',
    destination: 'Gdańsk',
    cargoDescription: 'Pallets',
    cargoWeightKg: 1000,
    distanceKm: 480,
    plannedPickupDate: '2027-01-10T08:00',
    plannedDeliveryDate: '2027-01-11T08:00',
  };

  it('marks required fields and shows messages on empty submit without calling the API', async () => {
    const { fixture, component, el } = await create();
    el.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await fixture.whenStable();

    expect(component.form.invalid).toBe(true);
    expect(component.form.controls.customerName.hasError('required')).toBe(true);
    expect(el.querySelector('#customerName-error')?.textContent).toContain('Customer is required.');
    expect(el.querySelector('#cargoWeightKg-error')?.textContent).toContain('Cargo weight is required.');
    httpMock.expectNone('/api/transport-orders');
  });

  it('requires positive cargo weight and distance', async () => {
    const { component } = await create();
    component.form.patchValue({ ...valid, cargoWeightKg: 0, distanceKm: -5 });
    expect(component.form.controls.cargoWeightKg.hasError('positive')).toBe(true);
    expect(component.form.controls.distanceKm.hasError('positive')).toBe(true);
    component.form.controls.cargoWeightKg.markAsTouched();
    expect(component.fieldError('cargoWeightKg')).toBe('Cargo weight must be greater than 0.');
  });

  it('requires planned delivery after planned pickup', async () => {
    const { fixture, component, el } = await create();
    component.form.patchValue({ ...valid, plannedDeliveryDate: '2027-01-10T08:00' });
    component.form.markAllAsTouched();
    await fixture.whenStable();

    expect(component.form.hasError('deliveryBeforePickup')).toBe(true);
    expect(el.querySelector('#plannedDeliveryDate-error')?.textContent).toContain(
      'Planned delivery must be after planned pickup.',
    );

    component.form.patchValue({ plannedDeliveryDate: '2027-01-10T09:00' });
    expect(component.form.valid).toBe(true);
  });

  it('posts a valid order with ISO dates and navigates to the details', async () => {
    const { component } = await create();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    component.form.setValue(valid);
    component.submit();

    const req = httpMock.expectOne('/api/transport-orders');
    expect(req.request.method).toBe('POST');
    expect(req.request.body.cargoWeightKg).toBe(1000);
    expect(req.request.body.plannedPickupDate).toBe(new Date('2027-01-10T08:00').toISOString());
    req.flush(makeOrder({ id: 42 }));

    expect(navigate).toHaveBeenCalledWith(['/transport-orders', 42]);
    expect(TestBed.inject(NotificationService).notifications()[0].kind).toBe('success');
  });

  it('shows backend ProblemDetails errors and maps field errors to controls', async () => {
    const { fixture, component, el } = await create();
    component.form.setValue(valid);
    component.submit();
    httpMock.expectOne('/api/transport-orders').flush(
      {
        title: 'One or more validation errors occurred.',
        status: 400,
        ruleId: 'POSITIVE_VALUES',
        errors: { CargoWeightKg: ['Cargo weight must be greater than zero.'] },
      },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(component.form.controls.cargoWeightKg.hasError('server')).toBe(true);
    expect(el.querySelector('#cargoWeightKg-error')?.textContent).toContain('Cargo weight must be greater than zero.');
    const alert = el.querySelector('[role="alert"]');
    expect(alert?.textContent).toContain('POSITIVE_VALUES');
    expect(TestBed.inject(NotificationService).notifications()[0].kind).toBe('error');
  });

  it('loads an existing order for editing and puts changes', async () => {
    const fixture = TestBed.createComponent(OrderForm);
    fixture.componentRef.setInput('id', '5');
    await fixture.whenStable();
    httpMock.expectOne('/api/transport-orders/5').flush(makeOrder({ id: 5 }));
    await fixture.whenStable();

    const component = fixture.componentInstance;
    expect(component.form.controls.customerName.value).toBe('Nordic Foods Sp. z o.o.');
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    component.submit();
    const req = httpMock.expectOne('/api/transport-orders/5');
    expect(req.request.method).toBe('PUT');
    req.flush(makeOrder({ id: 5 }));
  });

  it('disables editing of non-Draft orders', async () => {
    const fixture = TestBed.createComponent(OrderForm);
    fixture.componentRef.setInput('id', '6');
    await fixture.whenStable();
    httpMock.expectOne('/api/transport-orders/6').flush(makeOrder({ id: 6, status: 'Approved' }));
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Only Draft orders can be edited');
    expect(el.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(true);
  });
});
