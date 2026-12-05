import { Routes } from '@angular/router';

export const FLEET_ROUTES: Routes = [
  {
    path: '',
    title: 'Fleet · TMS',
    loadComponent: () => import('./vehicle-list').then((m) => m.VehicleList),
  },
  {
    path: 'new',
    title: 'New vehicle · TMS',
    loadComponent: () => import('./vehicle-form').then((m) => m.VehicleForm),
  },
  {
    path: ':id',
    title: 'Vehicle · TMS',
    loadComponent: () => import('./vehicle-details').then((m) => m.VehicleDetails),
  },
  {
    path: ':id/edit',
    title: 'Edit vehicle · TMS',
    loadComponent: () => import('./vehicle-form').then((m) => m.VehicleForm),
  },
];
