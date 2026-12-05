import { TransportOrderDto } from './transport-order.models';

export interface DashboardSummaryDto {
  totalTransportOrders: number;
  draftOrders: number;
  approvedOrders: number;
  activeShipments: number;
  deliveredShipments: number;
  availableVehicles: number;
  totalTransportCosts: number;
  currency: string;
  recentTransportOrders: TransportOrderDto[];
}
