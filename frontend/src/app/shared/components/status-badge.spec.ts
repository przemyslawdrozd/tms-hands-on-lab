import { TestBed } from '@angular/core/testing';
import { StatusBadge } from './status-badge';

describe('StatusBadge', () => {
  async function render(status: string): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(StatusBadge);
    fixture.componentRef.setInput('status', status);
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).querySelector('span')!;
  }

  it.each([
    ['Draft', 'badge--neutral', 'Draft'],
    ['InTransit', 'badge--warning', 'In transit'],
    ['Delivered', 'badge--success', 'Delivered'],
    ['Settled', 'badge--settled', 'Settled'],
    ['Cancelled', 'badge--danger', 'Cancelled'],
    ['OutOfService', 'badge--danger', 'Out of service'],
    ['Available', 'badge--success', 'Available'],
  ])('renders %s with tone %s and label "%s"', async (status, cssClass, label) => {
    const span = await render(status);
    expect(span.classList).toContain('badge');
    expect(span.classList).toContain(cssClass);
    expect(span.textContent?.trim()).toBe(label);
    expect(span.dataset['status']).toBe(status);
  });

  it('falls back to the neutral tone for unknown statuses', async () => {
    const span = await render('Whatever');
    expect(span.classList).toContain('badge--neutral');
  });
});
