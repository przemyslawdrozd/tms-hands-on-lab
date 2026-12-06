import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DelayAlertDto } from '../models';
import { apiUrl } from './api-url';

@Injectable({ providedIn: 'root' })
export class AlertsService {
  private readonly http = inject(HttpClient);

  active(): Observable<DelayAlertDto[]> {
    return this.http.get<DelayAlertDto[]>(apiUrl('/api/alerts'), {
      params: new HttpParams().set('status', 'active'),
    });
  }
}
