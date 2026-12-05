import { ReservationStatus, VehicleStatus, VehicleType } from './enums';

export interface VehicleDto {
  id: number;
  registrationNumber: string;
  manufacturer: string;
  model: string;
  vehicleType: VehicleType;
  maxCapacityKg: number;
  status: VehicleStatus;
  createdAt: string;
  updatedAt: string;
}

export interface CreateVehicleRequest {
  registrationNumber: string;
  manufacturer: string;
  model: string;
  vehicleType: VehicleType;
  maxCapacityKg: number;
}

export interface UpdateVehicleRequest extends CreateVehicleRequest {
  status: VehicleStatus;
}

export interface VehicleReservationDto {
  id: number;
  vehicleId: number;
  transportOrderId: number;
  orderNumber: string;
  startsAt: string;
  endsAt: string;
  status: ReservationStatus;
  createdAt: string;
  releasedAt: string | null;
}

/** Query for GET /api/vehicles/available — either by order or by explicit window. */
export type VehicleAvailabilityQuery =
  | { transportOrderId: number }
  | { from: string; to: string; minCapacityKg?: number | null };
