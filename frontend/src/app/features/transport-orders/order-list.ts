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
import { TransportOrdersService } from '../../core/api/transport-orders.service';
import {
  TRANSPORT_ORDER_STATUSES,
  TransportOrderDto,
  TransportOrderStatus,
} from '../../core/models';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { StatusBadge } from '../../shared/components/status-badge';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

@Component({
  selector: 'app-order-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, DatePipe, DecimalPipe, Loading, ErrorState, StatusBadge, HumanizePipe],
  templateUrl: './order-list.html',
})
export class OrderList {
  private readonly ordersService = inject(TransportOrdersService);
  private readonly router = inject(Router);

  /** Bound from the `status` query parameter. */
  readonly status = input<string | undefined>();

  readonly statuses = TRANSPORT_ORDER_STATUSES;
  readonly orders = signal<TransportOrderDto[]>([]);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);
  readonly search = signal('');

  readonly selectedStatus = computed<TransportOrderStatus | null>(() => {
    const s = this.status();
    return s && (TRANSPORT_ORDER_STATUSES as readonly string[]).includes(s)
      ? (s as TransportOrderStatus)
      : null;
  });

  readonly filtered = computed(() => {
    const term = this.search().trim().toLowerCase();
    if (!term) {
      return this.orders();
    }
    return this.orders().filter((o) =>
      [o.orderNumber, o.customerName, o.origin, o.destination, o.assignedVehicleRegistration ?? '']
        .join(' ')
        .toLowerCase()
        .includes(term),
    );
  });

  constructor() {
    effect(() => {
      const status = this.selectedStatus();
      untracked(() => this.load(status));
    });
  }

  load(status = this.selectedStatus()): void {
    this.loading.set(true);
    this.error.set(null);
    this.ordersService.list(status).subscribe({
      next: (orders) => {
        this.orders.set(orders);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(err);
        this.loading.set(false);
      },
    });
  }

  onStatusChange(value: string): void {
    void this.router.navigate(['/transport-orders'], {
      queryParams: { status: value || null },
    });
  }
}
