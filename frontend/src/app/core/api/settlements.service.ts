import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CreateSettlementRequest, SettlementDto } from '../models';
import { apiUrl } from './api-url';

@Injectable({ providedIn: 'root' })
export class SettlementsService {
  private readonly http = inject(HttpClient);

  list(): Observable<SettlementDto[]> {
    return this.http.get<SettlementDto[]>(apiUrl('/api/settlements'));
  }

  get(id: number): Observable<SettlementDto> {
    return this.http.get<SettlementDto>(apiUrl(`/api/settlements/${id}`));
  }

  /** POST /api/transport-orders/{id}/settlement — only for Delivered orders (BR-006, BR-007). */
  create(transportOrderId: number, request: CreateSettlementRequest): Observable<SettlementDto> {
    return this.http.post<SettlementDto>(
      apiUrl(`/api/transport-orders/${transportOrderId}/settlement`),
      request,
    );
  }
}
