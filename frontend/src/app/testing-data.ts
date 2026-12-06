import { DelayAlertDto, TransportOrderDto } from './core/models';

export function makeAlert(overrides: Partial<DelayAlertDto> = {}): DelayAlertDto {
  return {
    id: 1,
    transportOrderId: 2,
    shipmentId: 3,
    sourceEventId: 4,
    description: 'Traffic congestion',
    date: '2026-12-10T12:00:00Z',
    status: 'Open',
    ...overrides,
  };
}

export function makeOrder(overrides: Partial<TransportOrderDto> = {}): TransportOrderDto {
  return {
    id: 1,
    orderNumber: 'TO-2026-0001',
    customerName: 'Nordic Foods Sp. z o.o.',
    origin: 'Wrocław',
    destination: 'Gdańsk',
    cargoDescription: 'Pallets',
    cargoWeightKg: 8000,
    distanceKm: 480,
    plannedPickupDate: '2027-01-10T08:00:00Z',
    plannedDeliveryDate: '2027-01-11T08:00:00Z',
    assignedVehicleId: null,
    assignedVehicleRegistration: null,
    status: 'Draft',
    cancellationReason: null,
    shipmentId: null,
    settlementId: null,
    createdAt: '2026-12-01T08:00:00Z',
    updatedAt: '2026-12-01T08:00:00Z',
    ...overrides,
  };
}
