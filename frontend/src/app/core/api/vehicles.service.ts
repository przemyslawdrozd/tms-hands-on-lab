import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CreateVehicleRequest,
  UpdateVehicleRequest,
  VehicleAvailabilityQuery,
  VehicleDto,
  VehicleReservationDto,
  VehicleStatus,
} from '../models';
import { apiUrl } from './api-url';

@Injectable({ providedIn: 'root' })
export class VehiclesService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = apiUrl('/api/vehicles');

  list(status?: VehicleStatus | null): Observable<VehicleDto[]> {
    const params = status ? new HttpParams().set('status', status) : undefined;
    return this.http.get<VehicleDto[]>(this.baseUrl, { params });
  }

  get(id: number): Observable<VehicleDto> {
    return this.http.get<VehicleDto>(`${this.baseUrl}/${id}`);
  }

  create(request: CreateVehicleRequest): Observable<VehicleDto> {
    return this.http.post<VehicleDto>(this.baseUrl, request);
  }

  update(id: number, request: UpdateVehicleRequest): Observable<VehicleDto> {
    return this.http.put<VehicleDto>(`${this.baseUrl}/${id}`, request);
  }

  available(query: VehicleAvailabilityQuery): Observable<VehicleDto[]> {
    let params = new HttpParams();
    if ('transportOrderId' in query) {
      params = params.set('transportOrderId', query.transportOrderId);
    } else {
      params = params.set('from', query.from).set('to', query.to);
      if (query.minCapacityKg !== null && query.minCapacityKg !== undefined) {
        params = params.set('minCapacityKg', query.minCapacityKg);
      }
    }
    return this.http.get<VehicleDto[]>(`${this.baseUrl}/available`, { params });
  }

  reservations(id: number): Observable<VehicleReservationDto[]> {
    return this.http.get<VehicleReservationDto[]>(`${this.baseUrl}/${id}/reservations`);
  }
}
