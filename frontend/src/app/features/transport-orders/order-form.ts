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
import { TransportOrdersService } from '../../core/api/transport-orders.service';
import { ApiError } from '../../core/errors/api-error';
import { SaveTransportOrderRequest, TransportOrderDto } from '../../core/models';
import { NotificationService } from '../../core/notifications/notification.service';
import { fromDateTimeLocal, toDateTimeLocal } from '../../core/utils/date';
import {
  applyServerErrors,
  controlError,
  dateAfter,
  groupError,
  positiveNumber,
} from '../../core/utils/form-utils';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';

const LABELS: Record<string, string> = {
  customerName: 'Customer',
  origin: 'Origin',
  destination: 'Destination',
  cargoDescription: 'Cargo description',
  cargoWeightKg: 'Cargo weight',
  distanceKm: 'Distance',
  plannedPickupDate: 'Planned pickup',
  plannedDeliveryDate: 'Planned delivery',
};

/** Create (`/transport-orders/new`) and edit (`/transport-orders/:id/edit`, Draft only) form. */
@Component({
  selector: 'app-order-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Loading, ErrorState],
  templateUrl: './order-form.html',
})
export class OrderForm {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly ordersService = inject(TransportOrdersService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);

  /** Route parameter `:id` (absent when creating). */
  readonly id = input<string | undefined>();

  readonly isEdit = computed(() => !!this.id());
  readonly order = signal<TransportOrderDto | null>(null);
  readonly loading = signal(false);
  readonly loadError = signal<unknown>(null);
  readonly saving = signal(false);
  readonly saveError = signal<unknown>(null);
  readonly editable = computed(() => !this.isEdit() || this.order()?.status === 'Draft');

  readonly form = this.fb.group(
    {
      customerName: ['', [Validators.required, Validators.maxLength(200)]],
      origin: ['', [Validators.required, Validators.maxLength(200)]],
      destination: ['', [Validators.required, Validators.maxLength(200)]],
      cargoDescription: ['', [Validators.required, Validators.maxLength(500)]],
      cargoWeightKg: [null as number | null, [Validators.required, positiveNumber]],
      distanceKm: [null as number | null, [Validators.required, positiveNumber]],
      plannedPickupDate: ['', Validators.required],
      plannedDeliveryDate: ['', Validators.required],
    },
    { validators: dateAfter('plannedPickupDate', 'plannedDeliveryDate', 'deliveryBeforePickup') },
  );

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => (id ? this.load(Number(id)) : undefined));
    });
  }

  load(id = Number(this.id())): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.ordersService.get(id).subscribe({
      next: (order) => {
        this.order.set(order);
        this.form.reset({
          customerName: order.customerName,
          origin: order.origin,
          destination: order.destination,
          cargoDescription: order.cargoDescription,
          cargoWeightKg: order.cargoWeightKg,
          distanceKm: order.distanceKm,
          plannedPickupDate: toDateTimeLocal(order.plannedPickupDate),
          plannedDeliveryDate: toDateTimeLocal(order.plannedDeliveryDate),
        });
        if (order.status !== 'Draft') {
          this.form.disable();
        }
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

  get deliveryBeforePickup(): boolean {
    return groupError(this.form, 'deliveryBeforePickup', 'plannedDeliveryDate');
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || !this.editable()) {
      return;
    }
    const v = this.form.getRawValue();
    const request: SaveTransportOrderRequest = {
      customerName: v.customerName.trim(),
      origin: v.origin.trim(),
      destination: v.destination.trim(),
      cargoDescription: v.cargoDescription.trim(),
      cargoWeightKg: Number(v.cargoWeightKg),
      distanceKm: Number(v.distanceKm),
      plannedPickupDate: fromDateTimeLocal(v.plannedPickupDate) ?? '',
      plannedDeliveryDate: fromDateTimeLocal(v.plannedDeliveryDate) ?? '',
    };
    const id = this.id();
    const request$ = id
      ? this.ordersService.update(Number(id), request)
      : this.ordersService.create(request);

    this.saving.set(true);
    this.saveError.set(null);
    request$.subscribe({
      next: (order) => {
        this.saving.set(false);
        this.notifications.success(
          id ? 'Order updated' : 'Order created',
          `${order.orderNumber} saved as ${order.status}.`,
        );
        void this.router.navigate(['/transport-orders', order.id]);
      },
      error: (err: unknown) => {
        this.saving.set(false);
        const apiError = ApiError.from(err);
        applyServerErrors(this.form, apiError);
        this.saveError.set(apiError);
        this.notifications.fromError(apiError, 'Order could not be saved');
      },
    });
  }
}

