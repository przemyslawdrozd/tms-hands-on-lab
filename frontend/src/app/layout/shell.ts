import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ToastContainer } from '../shared/components/toast-container';

interface NavItem {
  path: string;
  label: string;
  icon: string;
}

@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ToastContainer],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  readonly navItems: NavItem[] = [
    { path: '/dashboard', label: 'Dashboard', icon: '▦' },
    { path: '/transport-orders', label: 'Transport orders', icon: '☰' },
    { path: '/fleet', label: 'Fleet', icon: '⛟' },
    { path: '/tracking', label: 'Tracking', icon: '⌖' },
    { path: '/alerts', label: 'Alerts', icon: '!' },
    { path: '/settlements', label: 'Settlements', icon: '₪' },
  ];
  readonly navOpen = signal(false);

  toggleNav(): void {
    this.navOpen.update((open) => !open);
  }

  closeNav(): void {
    this.navOpen.set(false);
  }
}
