import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { testProviders } from './testing';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: testProviders(),
    }).compileComponents();
  });

  it('renders the application shell', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('app-shell')).not.toBeNull();
    expect(el.querySelector('header')?.textContent).toContain('AI Engineering Lab');
  });
});
