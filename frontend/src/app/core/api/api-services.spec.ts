import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DashboardService } from './dashboard.service';
import { SettlementsService } from './settlements.service';
import { ShipmentsService } from './shipments.service';
import { TransportOrdersService } from './transport-orders.service';
import { VehiclesService } from './vehicles.service';

describe('API services', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  describe('TransportOrdersService', () => {
    let service: TransportOrdersService;
    beforeEach(() => (service = TestBed.inject(TransportOrdersService)));

    it('lists orders with and without status filter', () => {
      service.list().subscribe();
      const all = httpMock.expectOne((r) => r.url === '/api/transport-orders');
      expect(all.request.method).toBe('GET');
      expect(all.request.params.has('status')).toBe(false);
      all.flush([]);

      service.list('Approved').subscribe();
      const filtered = httpMock.expectOne('/api/transport-orders?status=Approved');
      filtered.flush([]);
    });

    it('creates and updates orders', () => {
      const body = {
        customerName: 'ACME',
        origin: 'Wrocław',
        destination: 'Gdańsk',
        cargoDescription: 'Pallets',
        cargoWeightKg: 1000,
        distanceKm: 480,
        plannedPickupDate: '2027-01-10T08:00:00.000Z',
        plannedDeliveryDate: '2027-01-11T08:00:00.000Z',
      };
      service.create(body).subscribe();
      const post = httpMock.expectOne('/api/transport-orders');
      expect(post.request.method).toBe('POST');
      expect(post.request.body).toEqual(body);
      post.flush({});

      service.update(7, body).subscribe();
      const put = httpMock.expectOne('/api/transport-orders/7');
      expect(put.request.method).toBe('PUT');
      put.flush({});
    });

    it('calls lifecycle endpoints', () => {
      service.approve(1).subscribe();
      expect(httpMock.expectOne('/api/transport-orders/1/approve').request.method).toBe('POST');

      service.assignVehicle(1, 5).subscribe();
      const assign = httpMock.expectOne('/api/transport-orders/1/assign-vehicle');
      expect(assign.request.body).toEqual({ vehicleId: 5 });

      service.cancel(1, '  customer request ').subscribe();
      expect(httpMock.expectOne('/api/transport-orders/1/cancel').request.body).toEqual({
        reason: 'customer request',
      });

      service.cancel(2).subscribe();
      expect(httpMock.expectOne('/api/transport-orders/2/cancel').request.body).toEqual({});

      service.startShipment(1).subscribe();
      expect(httpMock.expectOne('/api/transport-orders/1/start-shipment').request.method).toBe('POST');
    });
  });

  describe('VehiclesService', () => {
    let service: VehiclesService;
    beforeEach(() => (service = TestBed.inject(VehiclesService)));

    it('queries availability by transport order', () => {
      service.available({ transportOrderId: 12 }).subscribe();
      httpMock.expectOne('/api/vehicles/available?transportOrderId=12').flush([]);
    });

    it('queries availability by window and optional capacity', () => {
      service.available({ from: '2027-01-01T00:00:00.000Z', to: '2027-01-02T00:00:00.000Z', minCapacityKg: 5000 }).subscribe();
      const req = httpMock.expectOne((r) => r.url === '/api/vehicles/available');
      expect(req.request.params.get('from')).toBe('2027-01-01T00:00:00.000Z');
      expect(req.request.params.get('to')).toBe('2027-01-02T00:00:00.000Z');
      expect(req.request.params.get('minCapacityKg')).toBe('5000');
      expect(req.request.params.has('transportOrderId')).toBe(false);
      req.flush([]);

      service.available({ from: 'a', to: 'b', minCapacityKg: null }).subscribe();
      const noCapacity = httpMock.expectOne((r) => r.url === '/api/vehicles/available');
      expect(noCapacity.request.params.has('minCapacityKg')).toBe(false);
      noCapacity.flush([]);
    });

    it('gets, creates, updates vehicles and reads reservations', () => {
      service.list('Available').subscribe();
      httpMock.expectOne('/api/vehicles?status=Available').flush([]);
      service.get(3).subscribe();
      httpMock.expectOne('/api/vehicles/3').flush({});
      service.reservations(3).subscribe();
      httpMock.expectOne('/api/vehicles/3/reservations').flush([]);
      const v = { registrationNumber: 'DW 1', manufacturer: 'MAN', model: 'TGX', vehicleType: 'HeavyTruck' as const, maxCapacityKg: 24000 };
      service.create(v).subscribe();
      expect(httpMock.expectOne('/api/vehicles').request.method).toBe('POST');
      service.update(3, { ...v, status: 'Maintenance' }).subscribe();
      const put = httpMock.expectOne('/api/vehicles/3');
      expect(put.request.method).toBe('PUT');
      expect(put.request.body.status).toBe('Maintenance');
    });
  });

  describe('ShipmentsService', () => {
    it('lists, reads events, adds events and delivers', () => {
      const service = TestBed.inject(ShipmentsService);
      service.list('InTransit').subscribe();
      httpMock.expectOne('/api/shipments?status=InTransit').flush([]);
      service.events(4).subscribe();
      httpMock.expectOne('/api/shipments/4/events').flush([]);
      service.addEvent(4, { eventType: 'ShipmentDelayed', location: 'Łódź', description: 'Traffic' }).subscribe();
      const add = httpMock.expectOne('/api/shipments/4/events');
      expect(add.request.method).toBe('POST');
      expect(add.request.body.eventType).toBe('ShipmentDelayed');
      service.deliver(4).subscribe();
      const deliver = httpMock.expectOne('/api/shipments/4/deliver');
      expect(deliver.request.method).toBe('POST');
      expect(deliver.request.body).toEqual({});
    });
  });

  describe('SettlementsService & DashboardService', () => {
    it('creates a settlement via the transport order endpoint', () => {
      const service = TestBed.inject(SettlementsService);
      service.create(9, { ratePerKm: 4.5, additionalCharges: [{ description: 'Toll', amount: 120 }] }).subscribe();
      const req = httpMock.expectOne('/api/transport-orders/9/settlement');
      expect(req.request.method).toBe('POST');
      expect(req.request.body.additionalCharges).toHaveLength(1);
      service.list().subscribe();
      httpMock.expectOne('/api/settlements').flush([]);
      service.get(2).subscribe();
      httpMock.expectOne('/api/settlements/2').flush({});
    });

    it('loads the dashboard summary', () => {
      TestBed.inject(DashboardService).summary().subscribe();
      httpMock.expectOne('/api/dashboard/summary').flush({});
    });
  });
});
