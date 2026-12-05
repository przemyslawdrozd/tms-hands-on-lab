import { TransportOrderStatus } from './enums';

export interface TransportOrderDto {
  id: number;
  orderNumber: string;
  customerName: string;
  origin: string;
  destination: string;
  cargoDescription: string;
  cargoWeightKg: number;
  distanceKm: number;
  plannedPickupDate: string;
  plannedDeliveryDate: string;
  assignedVehicleId: number | null;
  assignedVehicleRegistration: string | null;
  status: TransportOrderStatus;
  cancellationReason: string | null;
  shipmentId: number | null;
  settlementId: number | null;
  createdAt: string;
  updatedAt: string;
}

/** Body of POST and PUT /api/transport-orders. */
export interface SaveTransportOrderRequest {
  customerName: string;
  origin: string;
  destination: string;
  cargoDescription: string;
  cargoWeightKg: number;
  distanceKm: number;
  plannedPickupDate: string;
  plannedDeliveryDate: string;
}

export interface AssignVehicleRequest {
  vehicleId: number;
}

export interface CancelTransportOrderRequest {
  reason?: string;
}
