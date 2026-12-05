import { Routes } from '@angular/router';

/** The settlement form lives at /transport-orders/:id/settle (see transport-orders.routes.ts). */
export const SETTLEMENT_ROUTES: Routes = [
  {
    path: '',
    title: 'Settlements · TMS',
    loadComponent: () => import('./settlement-list').then((m) => m.SettlementList),
  },
  {
    path: ':id',
    title: 'Settlement · TMS',
    loadComponent: () => import('./settlement-details').then((m) => m.SettlementDetails),
  },
];
