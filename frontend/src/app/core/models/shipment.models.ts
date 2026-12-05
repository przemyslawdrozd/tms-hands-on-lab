import { ManualTrackingEventType, ShipmentStatus, TrackingEventType } from './enums';

export interface ShipmentDto {
  id: number;
  transportOrderId: number;
  orderNumber: string;
  customerName: string;
  vehicleId: number;
  vehicleRegistration: string;
  origin: string;
  destination: string;
  status: ShipmentStatus;
  startedAt: string;
  deliveredAt: string | null;
  lastEventType: TrackingEventType | null;
  lastEventAt: string | null;
}

export interface TrackingEventDto {
  id: number;
  shipmentId: number;
  eventType: TrackingEventType;
  location: string;
  description: string;
  timestamp: string;
}

export interface AddTrackingEventRequest {
  eventType: ManualTrackingEventType;
  location: string;
  description: string;
  timestamp?: string;
}

export interface DeliverShipmentRequest {
  location?: string;
  description?: string;
}
