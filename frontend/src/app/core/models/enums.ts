export const TRANSPORT_ORDER_STATUSES = [
  'Draft',
  'Approved',
  'Assigned',
  'InTransit',
  'Delivered',
  'Settled',
  'Cancelled',
] as const;
export type TransportOrderStatus = (typeof TRANSPORT_ORDER_STATUSES)[number];

export const VEHICLE_STATUSES = [
  'Available',
  'Reserved',
  'InTransit',
  'Maintenance',
  'OutOfService',
] as const;
export type VehicleStatus = (typeof VEHICLE_STATUSES)[number];

/** Statuses a user may set manually (Reserved / InTransit are system-managed). */
export const MANUAL_VEHICLE_STATUSES: readonly VehicleStatus[] = [
  'Available',
  'Maintenance',
  'OutOfService',
];

export const VEHICLE_TYPES = ['Van', 'LightTruck', 'HeavyTruck', 'Refrigerated'] as const;
export type VehicleType = (typeof VEHICLE_TYPES)[number];

export const RESERVATION_STATUSES = ['Active', 'Released', 'Completed'] as const;
export type ReservationStatus = (typeof RESERVATION_STATUSES)[number];

export const SHIPMENT_STATUSES = ['InTransit', 'Delivered'] as const;
export type ShipmentStatus = (typeof SHIPMENT_STATUSES)[number];

export const TRACKING_EVENT_TYPES = [
  'ShipmentStarted',
  'VehicleDeparted',
  'LocationUpdated',
  'ShipmentDelayed',
  'ShipmentDelivered',
] as const;
export type TrackingEventType = (typeof TRACKING_EVENT_TYPES)[number];

/** Event types that may be added manually (the others are created by the system). */
export const MANUAL_TRACKING_EVENT_TYPES = [
  'VehicleDeparted',
  'LocationUpdated',
  'ShipmentDelayed',
] as const;
export type ManualTrackingEventType = (typeof MANUAL_TRACKING_EVENT_TYPES)[number];
