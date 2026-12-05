import { DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { VehiclesService } from '../../core/api/vehicles.service';
import { VEHICLE_STATUSES, VehicleDto, VehicleStatus } from '../../core/models';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { StatusBadge } from '../../shared/components/status-badge';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';
import { VehicleAvailability } from './vehicle-availability';

@Component({
  selector: 'app-vehicle-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, DecimalPipe, Loading, ErrorState, StatusBadge, HumanizePipe, VehicleAvailability],
  templateUrl: './vehicle-list.html',
})
export class VehicleList {
  private readonly vehiclesService = inject(VehiclesService);
  private readonly router = inject(Router);

  /** Bound from the `status` query parameter. */
  readonly status = input<string | undefined>();

  readonly statuses = VEHICLE_STATUSES;
  readonly vehicles = signal<VehicleDto[]>([]);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);

  readonly selectedStatus = computed<VehicleStatus | null>(() => {
    const s = this.status();
    return s && (VEHICLE_STATUSES as readonly string[]).includes(s) ? (s as VehicleStatus) : null;
  });

  readonly totalCapacityKg = computed(() =>
    this.vehicles().reduce((sum, v) => sum + v.maxCapacityKg, 0),
  );

  constructor() {
    effect(() => {
      const status = this.selectedStatus();
      untracked(() => this.load(status));
    });
  }

  load(status = this.selectedStatus()): void {
    this.loading.set(true);
    this.error.set(null);
    this.vehiclesService.list(status).subscribe({
      next: (vehicles) => {
        this.vehicles.set(vehicles);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(err);
        this.loading.set(false);
      },
    });
  }

  onStatusChange(value: string): void {
    void this.router.navigate(['/fleet'], { queryParams: { status: value || null } });
  }
}
