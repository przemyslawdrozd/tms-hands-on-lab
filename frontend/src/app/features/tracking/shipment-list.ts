import { DatePipe } from '@angular/common';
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
import { ShipmentsService } from '../../core/api/shipments.service';
import { SHIPMENT_STATUSES, ShipmentDto, ShipmentStatus } from '../../core/models';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { StatusBadge } from '../../shared/components/status-badge';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

/** Query param value showing every shipment; without a status param only active (InTransit) ones are listed. */
export const ALL_SHIPMENTS = 'All';

@Component({
  selector: 'app-shipment-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, DatePipe, Loading, ErrorState, StatusBadge, HumanizePipe],
  templateUrl: './shipment-list.html',
})
export class ShipmentList {
  private readonly shipmentsService = inject(ShipmentsService);
  private readonly router = inject(Router);

  /** Bound from the `status` query parameter (default: InTransit). */
  readonly status = input<string | undefined>();

  readonly statuses = SHIPMENT_STATUSES;
  readonly allValue = ALL_SHIPMENTS;
  readonly shipments = signal<ShipmentDto[]>([]);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);
  readonly search = signal('');

  readonly selectedStatus = computed<ShipmentStatus | typeof ALL_SHIPMENTS>(() => {
    const s = this.status();
    if (s === ALL_SHIPMENTS) {
      return ALL_SHIPMENTS;
    }
    return s && (SHIPMENT_STATUSES as readonly string[]).includes(s)
      ? (s as ShipmentStatus)
      : 'InTransit';
  });

  readonly filtered = computed(() => {
    const term = this.search().trim().toLowerCase();
    if (!term) {
      return this.shipments();
    }
    return this.shipments().filter((s) =>
      [s.orderNumber, s.customerName, s.vehicleRegistration, s.origin, s.destination]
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
    this.shipmentsService.list(status === ALL_SHIPMENTS ? null : status).subscribe({
      next: (shipments) => {
        this.shipments.set(shipments);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(err);
        this.loading.set(false);
      },
    });
  }

  onStatusChange(value: string): void {
    void this.router.navigate(['/tracking'], {
      queryParams: { status: value === 'InTransit' ? null : value },
    });
  }
}
