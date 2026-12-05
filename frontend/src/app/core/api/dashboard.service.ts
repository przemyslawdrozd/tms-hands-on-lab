import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DashboardSummaryDto } from '../models';
import { apiUrl } from './api-url';

@Injectable({ providedIn: 'root' })
export class DashboardService {
  private readonly http = inject(HttpClient);

  summary(): Observable<DashboardSummaryDto> {
    return this.http.get<DashboardSummaryDto>(apiUrl('/api/dashboard/summary'));
  }
}
