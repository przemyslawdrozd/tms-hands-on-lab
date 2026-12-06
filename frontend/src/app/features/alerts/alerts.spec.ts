import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { testProviders } from '../../testing';
import { makeAlert } from '../../testing-data';
import { Alerts } from './alerts';

describe('Alerts', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [Alerts], providers: testProviders() });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads on entry, renders details and refreshes to an empty state', async () => {
    const fixture = TestBed.createComponent(Alerts);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[role="status"]')?.textContent).toContain('Loading alerts');
    http.expectOne('/api/alerts?status=active').flush([
      makeAlert({ id: 9, shipmentId: 12, transportOrderId: 13, sourceEventId: 14 }),
    ]);
    await fixture.whenStable();

    const row = el.querySelector('tbody tr')!;
    expect(row.textContent).toContain('Traffic congestion');
    expect(row.textContent).toContain('2026-12-10');
    expect(row.textContent).toContain('Open');
    expect(row.textContent).toContain('#9');
    expect(row.textContent).toContain('#14');
    expect(row.querySelector('a[href="/tracking/12"]')?.textContent).toContain('#12');
    expect(row.querySelector('a[href="/transport-orders/13"]')?.textContent).toContain('#13');

    el.querySelector<HTMLButtonElement>('button')!.click();
    http.expectOne('/api/alerts?status=active').flush([]);
    await fixture.whenStable();
    expect(el.textContent).toContain('No active delay alerts.');
    expect(el.querySelector('tbody tr')).toBeNull();
  });

  it('shows an error and retries the active list', async () => {
    const fixture = TestBed.createComponent(Alerts);
    await fixture.whenStable();
    http.expectOne('/api/alerts?status=active').flush(
      { title: 'Bad request', status: 400 },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Could not load alerts');
    el.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    http.expectOne('/api/alerts?status=active').flush([]);
    await fixture.whenStable();
    expect(el.textContent).toContain('No active delay alerts.');
  });
});
