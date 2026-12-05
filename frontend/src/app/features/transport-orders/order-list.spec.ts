import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { testProviders } from '../../testing';
import { makeOrder } from '../../testing-data';
import { OrderList } from './order-list';

describe('OrderList', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [OrderList], providers: testProviders() });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('renders the orders table with status badges', async () => {
    const fixture = TestBed.createComponent(OrderList);
    await fixture.whenStable();
    httpMock.expectOne('/api/transport-orders').flush([
      makeOrder(),
      makeOrder({ id: 2, orderNumber: 'TO-2026-0002', status: 'Approved', customerName: 'Baltic Steel' }),
    ]);
    await fixture.whenStable();

    const rows = (fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('TO-2026-0001');
    expect(rows[0].textContent).toContain('Wrocław → Gdańsk');
    expect(rows[1].querySelector('.badge')?.classList).toContain('badge--info');
    expect(rows[1].querySelector('a')?.getAttribute('href')).toBe('/transport-orders/2');
  });

  it('requests the selected status filter from the query parameter', async () => {
    const fixture = TestBed.createComponent(OrderList);
    fixture.componentRef.setInput('status', 'Approved');
    await fixture.whenStable();
    httpMock.expectOne('/api/transport-orders?status=Approved').flush([]);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No transport orders match');
  });

  it('filters rows client-side by search text', async () => {
    const fixture = TestBed.createComponent(OrderList);
    await fixture.whenStable();
    httpMock.expectOne('/api/transport-orders').flush([
      makeOrder(),
      makeOrder({ id: 2, orderNumber: 'TO-2026-0002', customerName: 'Baltic Steel' }),
    ]);
    fixture.componentInstance.search.set('baltic');
    await fixture.whenStable();
    const rows = (fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr');
    expect(rows).toHaveLength(1);
    expect(rows[0].textContent).toContain('Baltic Steel');
  });
});
