import { DatePipe, DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { VehiclesService } from '../../core/api/vehicles.service';
import { VehicleDto, VehicleReservationDto } from '../../core/models';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { StatusBadge } from '../../shared/components/status-badge';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

@Component({
  selector: 'app-vehicle-details',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, DatePipe, DecimalPipe, Loading, ErrorState, StatusBadge, HumanizePipe],
  templateUrl: './vehicle-details.html',
})
export class VehicleDetails {
  private readonly vehiclesService = inject(VehiclesService);

  /** Route parameter `:id`. */
  readonly id = input.required<string>();

  readonly vehicle = signal<VehicleDto | null>(null);
  readonly reservations = signal<VehicleReservationDto[]>([]);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);

  constructor() {
    effect(() => {
      const id = Number(this.id());
      untracked(() => this.load(id));
    });
  }

  load(id = Number(this.id())): void {
    this.loading.set(true);
    this.error.set(null);
    forkJoin({
      vehicle: this.vehiclesService.get(id),
      reservations: this.vehiclesService.reservations(id),
    }).subscribe({
      next: ({ vehicle, reservations }) => {
        this.vehicle.set(vehicle);
        this.reservations.set(reservations);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(err);
        this.loading.set(false);
      },
    });
  }
}
