import { TransportOrderDto } from './core/models';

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
