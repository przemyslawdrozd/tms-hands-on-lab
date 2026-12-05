import { Routes } from '@angular/router';

export const TRACKING_ROUTES: Routes = [
  {
    path: '',
    title: 'Tracking · TMS',
    loadComponent: () => import('./shipment-list').then((m) => m.ShipmentList),
  },
  {
    path: ':id',
    title: 'Shipment · TMS',
    loadComponent: () => import('./shipment-details').then((m) => m.ShipmentDetails),
  },
];
