import { Routes } from '@angular/router';

export const TRANSPORT_ORDER_ROUTES: Routes = [
  {
    path: '',
    title: 'Transport orders · TMS',
    loadComponent: () => import('./order-list').then((m) => m.OrderList),
  },
  {
    path: 'new',
    title: 'New transport order · TMS',
    loadComponent: () => import('./order-form').then((m) => m.OrderForm),
  },
  {
    path: ':id',
    title: 'Transport order · TMS',
    loadComponent: () => import('./order-details').then((m) => m.OrderDetails),
  },
  {
    path: ':id/edit',
    title: 'Edit transport order · TMS',
    loadComponent: () => import('./order-form').then((m) => m.OrderForm),
  },
  {
    path: ':id/settle',
    title: 'Settle transport order · TMS',
    loadComponent: () =>
      import('../settlements/settlement-form').then((m) => m.SettlementForm),
  },
];
