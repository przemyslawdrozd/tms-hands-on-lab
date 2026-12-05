import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AddTrackingEventRequest,
  DeliverShipmentRequest,
  ShipmentDto,
  ShipmentStatus,
  TrackingEventDto,
} from '../models';
import { apiUrl } from './api-url';

@Injectable({ providedIn: 'root' })
export class ShipmentsService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = apiUrl('/api/shipments');

  list(status?: ShipmentStatus | null): Observable<ShipmentDto[]> {
    const params = status ? new HttpParams().set('status', status) : undefined;
    return this.http.get<ShipmentDto[]>(this.baseUrl, { params });
  }

  get(id: number): Observable<ShipmentDto> {
    return this.http.get<ShipmentDto>(`${this.baseUrl}/${id}`);
  }

  events(id: number): Observable<TrackingEventDto[]> {
    return this.http.get<TrackingEventDto[]>(`${this.baseUrl}/${id}/events`);
  }

  addEvent(id: number, request: AddTrackingEventRequest): Observable<TrackingEventDto> {
    return this.http.post<TrackingEventDto>(`${this.baseUrl}/${id}/events`, request);
  }

  deliver(id: number, request: DeliverShipmentRequest = {}): Observable<ShipmentDto> {
    return this.http.post<ShipmentDto>(`${this.baseUrl}/${id}/deliver`, request);
  }
}
