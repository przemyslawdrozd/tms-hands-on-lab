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
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { VehiclesService } from '../../core/api/vehicles.service';
import { ApiError } from '../../core/errors/api-error';
import {
  CreateVehicleRequest,
  MANUAL_VEHICLE_STATUSES,
  VEHICLE_TYPES,
  VehicleDto,
  VehicleStatus,
  VehicleType,
} from '../../core/models';
import { NotificationService } from '../../core/notifications/notification.service';
import { applyServerErrors, controlError, positiveNumber } from '../../core/utils/form-utils';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

const LABELS: Record<string, string> = {
  registrationNumber: 'Registration number',
  manufacturer: 'Manufacturer',
  model: 'Model',
  vehicleType: 'Vehicle type',
  maxCapacityKg: 'Max. capacity',
  status: 'Status',
};

@Component({
  selector: 'app-vehicle-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Loading, ErrorState, HumanizePipe],
  templateUrl: './vehicle-form.html',
})
export class VehicleForm {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly vehiclesService = inject(VehiclesService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);

  /** Route parameter `:id` (absent when creating). */
  readonly id = input<string | undefined>();

  readonly vehicleTypes = VEHICLE_TYPES;
  readonly isEdit = computed(() => !!this.id());
  readonly vehicle = signal<VehicleDto | null>(null);
  readonly loading = signal(false);
  readonly loadError = signal<unknown>(null);
  readonly saving = signal(false);
  readonly saveError = signal<unknown>(null);

  /** Manual statuses plus the current (possibly system-managed) status, so it can be kept. */
  readonly statusOptions = computed<VehicleStatus[]>(() => {
    const current = this.vehicle()?.status;
    return current && !MANUAL_VEHICLE_STATUSES.includes(current)
      ? [current, ...MANUAL_VEHICLE_STATUSES]
      : [...MANUAL_VEHICLE_STATUSES];
  });

  readonly form = this.fb.group({
    registrationNumber: ['', [Validators.required, Validators.maxLength(20)]],
    manufacturer: ['', [Validators.required, Validators.maxLength(100)]],
    model: ['', [Validators.required, Validators.maxLength(100)]],
    vehicleType: ['' as VehicleType | '', Validators.required],
    maxCapacityKg: [null as number | null, [Validators.required, positiveNumber]],
    status: ['Available' as VehicleStatus, Validators.required],
  });

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => (id ? this.load(Number(id)) : undefined));
    });
  }

  load(id = Number(this.id())): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.vehiclesService.get(id).subscribe({
      next: (vehicle) => {
        this.vehicle.set(vehicle);
        this.form.reset({
          registrationNumber: vehicle.registrationNumber,
          manufacturer: vehicle.manufacturer,
          model: vehicle.model,
          vehicleType: vehicle.vehicleType,
          maxCapacityKg: vehicle.maxCapacityKg,
          status: vehicle.status,
        });
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loadError.set(err);
        this.loading.set(false);
      },
    });
  }

  fieldError(name: string): string | null {
    return controlError(this.form.get(name), LABELS[name] ?? name);
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    const v = this.form.getRawValue();
    const base: CreateVehicleRequest = {
      registrationNumber: v.registrationNumber.trim(),
      manufacturer: v.manufacturer.trim(),
      model: v.model.trim(),
      vehicleType: v.vehicleType as VehicleType,
      maxCapacityKg: Number(v.maxCapacityKg),
    };
    const id = this.id();
    const request$ = id
      ? this.vehiclesService.update(Number(id), { ...base, status: v.status })
      : this.vehiclesService.create(base);

    this.saving.set(true);
    this.saveError.set(null);
    request$.subscribe({
      next: (vehicle) => {
        this.saving.set(false);
        this.notifications.success(id ? 'Vehicle updated' : 'Vehicle added', vehicle.registrationNumber);
        void this.router.navigate(['/fleet', vehicle.id]);
      },
      error: (err: unknown) => {
        this.saving.set(false);
        const apiError = ApiError.from(err);
        applyServerErrors(this.form, apiError);
        this.saveError.set(apiError);
        this.notifications.fromError(apiError, 'Vehicle could not be saved');
      },
    });
  }
}
