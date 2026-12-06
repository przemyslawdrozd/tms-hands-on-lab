import { Routes } from '@angular/router';

export const ALERT_ROUTES: Routes = [
  {
    path: '',
    title: 'Alerts · TMS',
    loadComponent: () => import('./alerts').then((m) => m.Alerts),
  },
];
