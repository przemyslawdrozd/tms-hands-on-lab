import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { VehiclesService } from '../../core/api/vehicles.service';
import { VehicleDto } from '../../core/models';
import { fromDateTimeLocal } from '../../core/utils/date';
import { controlError, dateAfter, groupError, positiveNumber } from '../../core/utils/form-utils';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { StatusBadge } from '../../shared/components/status-badge';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

/** Availability search: GET /api/vehicles/available?from=&to=&minCapacityKg= */
@Component({
  selector: 'app-vehicle-availability',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe, Loading, ErrorState, StatusBadge, HumanizePipe],
  templateUrl: './vehicle-availability.html',
})
export class VehicleAvailability {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly vehiclesService = inject(VehiclesService);

  readonly results = signal<VehicleDto[] | null>(null);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);

  readonly form = this.fb.group(
    {
      from: ['', Validators.required],
      to: ['', Validators.required],
      minCapacityKg: [null as number | null, positiveNumber],
    },
    { validators: dateAfter('from', 'to', 'toBeforeFrom') },
  );

  fieldError(name: 'from' | 'to' | 'minCapacityKg', label: string): string | null {
    return controlError(this.form.get(name), label);
  }

  get toBeforeFrom(): boolean {
    return groupError(this.form, 'toBeforeFrom', 'to');
  }

  search(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    const v = this.form.getRawValue();
    this.loading.set(true);
    this.error.set(null);
    this.vehiclesService
      .available({
        from: fromDateTimeLocal(v.from) ?? '',
        to: fromDateTimeLocal(v.to) ?? '',
        minCapacityKg: v.minCapacityKg === null || (v.minCapacityKg as unknown) === '' ? null : Number(v.minCapacityKg),
      })
      .subscribe({
        next: (vehicles) => {
          this.results.set(vehicles);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.error.set(err);
          this.results.set(null);
          this.loading.set(false);
        },
      });
  }
}

