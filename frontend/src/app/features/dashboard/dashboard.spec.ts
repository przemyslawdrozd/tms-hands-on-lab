import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DashboardSummaryDto } from '../../core/models';
import { testProviders } from '../../testing';
import { makeOrder } from '../../testing-data';
import { Dashboard } from './dashboard';

describe('Dashboard', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [Dashboard], providers: testProviders() });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  const summary: DashboardSummaryDto = {
    totalTransportOrders: 20,
    draftOrders: 3,
    approvedOrders: 3,
    activeShipments: 5,
    deliveredShipments: 5,
    availableVehicles: 3,
    totalTransportCosts: 12345.6,
    currency: 'PLN',
    recentTransportOrders: [makeOrder(), makeOrder({ id: 2, orderNumber: 'TO-2026-0002', status: 'InTransit' })],
  };

  it('shows a loading state, then KPIs and recent orders', async () => {
    const fixture = TestBed.createComponent(Dashboard);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[role="status"]')?.textContent).toContain('Loading dashboard');

    httpMock.expectOne('/api/dashboard/summary').flush(summary);
    await fixture.whenStable();

    const kpi = (name: string) => el.querySelector(`[data-kpi="${name}"] .kpi__value`)?.textContent?.trim();
    expect(kpi('total')).toBe('20');
    expect(kpi('draft')).toBe('3');
    expect(kpi('approved')).toBe('3');
    expect(kpi('active')).toBe('5');
    expect(kpi('delivered')).toBe('5');
    expect(kpi('vehicles')).toBe('3');
    expect(kpi('costs')).toContain('12,345.60');
    expect(kpi('costs')).toContain('PLN');

    const rows = el.querySelectorAll('tbody tr');
    expect(rows).toHaveLength(2);
    expect(rows[1].textContent).toContain('TO-2026-0002');
    expect(rows[1].querySelector('app-status-badge')?.textContent).toContain('In transit');
  });

  it('shows an error state with retry on failure', async () => {
    const fixture = TestBed.createComponent(Dashboard);
    await fixture.whenStable();
    httpMock
      .expectOne('/api/dashboard/summary')
      .flush({ title: 'Not found', status: 404, detail: 'Nope' }, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Could not load the dashboard');
    el.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    httpMock.expectOne('/api/dashboard/summary').flush(summary);
  });
});
