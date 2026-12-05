import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  SaveTransportOrderRequest,
  ShipmentDto,
  TransportOrderDto,
  TransportOrderStatus,
} from '../models';
import { apiUrl } from './api-url';

@Injectable({ providedIn: 'root' })
export class TransportOrdersService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = apiUrl('/api/transport-orders');

  list(status?: TransportOrderStatus | null): Observable<TransportOrderDto[]> {
    const params = status ? new HttpParams().set('status', status) : undefined;
    return this.http.get<TransportOrderDto[]>(this.baseUrl, { params });
  }

  get(id: number): Observable<TransportOrderDto> {
    return this.http.get<TransportOrderDto>(`${this.baseUrl}/${id}`);
  }

  create(request: SaveTransportOrderRequest): Observable<TransportOrderDto> {
    return this.http.post<TransportOrderDto>(this.baseUrl, request);
  }

  update(id: number, request: SaveTransportOrderRequest): Observable<TransportOrderDto> {
    return this.http.put<TransportOrderDto>(`${this.baseUrl}/${id}`, request);
  }

  approve(id: number): Observable<TransportOrderDto> {
    return this.http.post<TransportOrderDto>(`${this.baseUrl}/${id}/approve`, {});
  }

  assignVehicle(id: number, vehicleId: number): Observable<TransportOrderDto> {
    return this.http.post<TransportOrderDto>(`${this.baseUrl}/${id}/assign-vehicle`, { vehicleId });
  }

  cancel(id: number, reason?: string | null): Observable<TransportOrderDto> {
    const body = reason?.trim() ? { reason: reason.trim() } : {};
    return this.http.post<TransportOrderDto>(`${this.baseUrl}/${id}/cancel`, body);
  }

  startShipment(id: number): Observable<ShipmentDto> {
    return this.http.post<ShipmentDto>(`${this.baseUrl}/${id}/start-shipment`, {});
  }
}
