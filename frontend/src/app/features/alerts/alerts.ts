import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AlertsService } from '../../core/api/alerts.service';
import { DelayAlertDto } from '../../core/models';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';

@Component({
  selector: 'app-alerts',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink, ErrorState, Loading],
  templateUrl: './alerts.html',
})
export class Alerts {
  private readonly alertsService = inject(AlertsService);
  readonly alerts = signal<DelayAlertDto[]>([]);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.alertsService.active().subscribe({
      next: (alerts) => {
        this.alerts.set(alerts);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.error.set(error);
        this.loading.set(false);
      },
    });
  }
}
