import { DatePipe, DecimalPipe } from '@angular/common';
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
import { Observable } from 'rxjs';
import { TransportOrdersService } from '../../core/api/transport-orders.service';
import { VehiclesService } from '../../core/api/vehicles.service';
import { TransportOrderDto, TransportOrderStatus, VehicleDto } from '../../core/models';
import { NotificationService } from '../../core/notifications/notification.service';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { StatusBadge } from '../../shared/components/status-badge';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

const CANCELLABLE: readonly TransportOrderStatus[] = ['Draft', 'Approved', 'Assigned'];

@Component({
  selector: 'app-order-details',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, DatePipe, DecimalPipe, Loading, ErrorState, StatusBadge, HumanizePipe],
  templateUrl: './order-details.html',
})
export class OrderDetails {
  private readonly ordersService = inject(TransportOrdersService);
  private readonly vehiclesService = inject(VehiclesService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);

  /** Route parameter `:id`. */
  readonly id = input.required<string>();

  readonly order = signal<TransportOrderDto | null>(null);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);
  readonly busy = signal(false);
  readonly actionError = signal<unknown>(null);

  readonly assignOpen = signal(false);
  readonly vehicles = signal<VehicleDto[]>([]);
  readonly vehiclesLoading = signal(false);
  readonly vehiclesError = signal<unknown>(null);
  readonly selectedVehicleId = signal<number | null>(null);

  readonly cancelOpen = signal(false);
  readonly cancelReason = signal('');

  readonly status = computed(() => this.order()?.status ?? null);
  readonly canEdit = computed(() => this.status() === 'Draft');
  readonly canApprove = computed(() => this.status() === 'Draft');
  readonly canAssign = computed(() => this.status() === 'Approved');
  readonly canStart = computed(() => this.status() === 'Assigned');
  readonly canSettle = computed(() => this.status() === 'Delivered');
  readonly canCancel = computed(() => {
    const s = this.status();
    return !!s && CANCELLABLE.includes(s);
  });

  constructor() {
    effect(() => {
      const id = Number(this.id());
      untracked(() => this.load(id));
    });
  }

  private get orderId(): number {
    return Number(this.id());
  }

  load(id = this.orderId): void {
    this.loading.set(true);
    this.error.set(null);
    this.ordersService.get(id).subscribe({
      next: (order) => {
        this.order.set(order);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(err);
        this.loading.set(false);
      },
    });
  }

  approve(): void {
    this.run(this.ordersService.approve(this.orderId), 'Order approved', 'Approval failed');
  }

  openAssign(): void {
    this.assignOpen.set(true);
    this.cancelOpen.set(false);
    this.selectedVehicleId.set(null);
    this.loadAvailableVehicles();
  }

  loadAvailableVehicles(): void {
    this.vehiclesLoading.set(true);
    this.vehiclesError.set(null);
    this.vehiclesService.available({ transportOrderId: this.orderId }).subscribe({
      next: (vehicles) => {
        this.vehicles.set(vehicles);
        this.vehiclesLoading.set(false);
      },
      error: (err: unknown) => {
        this.vehiclesError.set(err);
        this.vehiclesLoading.set(false);
      },
    });
  }

  assign(): void {
    const vehicleId = this.selectedVehicleId();
    if (vehicleId === null) {
      return;
    }
    this.run(this.ordersService.assignVehicle(this.orderId, vehicleId), 'Vehicle assigned', 'Assignment failed', () =>
      this.assignOpen.set(false),
    );
  }

  openCancel(): void {
    this.cancelOpen.set(true);
    this.assignOpen.set(false);
    this.cancelReason.set('');
  }

  confirmCancel(): void {
    this.run(this.ordersService.cancel(this.orderId, this.cancelReason()), 'Order cancelled', 'Cancellation failed', () =>
      this.cancelOpen.set(false),
    );
  }

  startShipment(): void {
    this.busy.set(true);
    this.actionError.set(null);
    this.ordersService.startShipment(this.orderId).subscribe({
      next: (shipment) => {
        this.busy.set(false);
        this.notifications.success('Shipment started', `Shipment #${shipment.id} is in transit.`);
        void this.router.navigate(['/tracking', shipment.id]);
      },
      error: (err: unknown) => this.fail(err, 'Could not start shipment'),
    });
  }

  private run(
    request: Observable<TransportOrderDto>,
    successTitle: string,
    failureTitle: string,
    onSuccess?: () => void,
  ): void {
    this.busy.set(true);
    this.actionError.set(null);
    request.subscribe({
      next: (order) => {
        this.order.set(order);
        this.busy.set(false);
        onSuccess?.();
        this.notifications.success(successTitle, `${order.orderNumber} is now ${order.status}.`);
      },
      error: (err: unknown) => this.fail(err, failureTitle),
    });
  }

  private fail(err: unknown, title: string): void {
    this.busy.set(false);
    this.actionError.set(err);
    this.notifications.fromError(err, title);
  }
}

