import { TestBed } from '@angular/core/testing';
import { Shell } from './shell';
import { testProviders } from '../testing';
import { NotificationService } from '../core/notifications/notification.service';

describe('Shell (layout)', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [Shell], providers: testProviders() });
  });

  it('renders header, main navigation with all feature links and a main area', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    const nav = el.querySelector('nav[aria-label="Main navigation"]');
    expect(nav).not.toBeNull();
    const links = Array.from(nav!.querySelectorAll('a')).map((a) => a.getAttribute('href'));
    expect(links).toEqual([
      '/dashboard',
      '/transport-orders',
      '/fleet',
      '/tracking',
      '/alerts',
      '/settlements',
    ]);
    expect(el.querySelector('main#main-content router-outlet')).not.toBeNull();
    expect(el.querySelector('.skip-link')?.getAttribute('href')).toBe('#main-content');
  });

  it('toggles the navigation on small screens', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.header__menu')!;
    expect(button.getAttribute('aria-expanded')).toBe('false');
    button.click();
    await fixture.whenStable();
    expect(button.getAttribute('aria-expanded')).toBe('true');
  });

  it('renders toast notifications', async () => {
    const fixture = TestBed.createComponent(Shell);
    TestBed.inject(NotificationService).error('Boom', 'Something failed');
    await fixture.whenStable();
    const toast = (fixture.nativeElement as HTMLElement).querySelector('.toast--error');
    expect(toast?.getAttribute('role')).toBe('alert');
    expect(toast?.textContent).toContain('Something failed');
  });
});
