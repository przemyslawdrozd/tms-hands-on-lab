import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'dashboard',
    title: 'Dashboard · TMS',
    loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.Dashboard),
  },
  {
    path: 'transport-orders',
    loadChildren: () =>
      import('./features/transport-orders/transport-orders.routes').then(
        (m) => m.TRANSPORT_ORDER_ROUTES,
      ),
  },
  {
    path: 'fleet',
    loadChildren: () => import('./features/fleet/fleet.routes').then((m) => m.FLEET_ROUTES),
  },
  {
    path: 'tracking',
    loadChildren: () =>
      import('./features/tracking/tracking.routes').then((m) => m.TRACKING_ROUTES),
  },
  {
    path: 'alerts',
    loadChildren: () => import('./features/alerts/alerts.routes').then((m) => m.ALERT_ROUTES),
  },
  {
    path: 'settlements',
    loadChildren: () =>
      import('./features/settlements/settlements.routes').then((m) => m.SETTLEMENT_ROUTES),
  },
  {
    path: '**',
    title: 'Not found · TMS',
    loadComponent: () => import('./shared/components/not-found').then((m) => m.NotFound),
  },
];
