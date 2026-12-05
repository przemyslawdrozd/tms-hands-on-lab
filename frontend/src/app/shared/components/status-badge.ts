import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { humanize } from '../pipes/humanize.pipe';

export type BadgeTone = 'neutral' | 'info' | 'primary' | 'warning' | 'success' | 'settled' | 'danger';

const STATUS_TONES: Record<string, BadgeTone> = {
  // Transport orders
  Draft: 'neutral',
  Approved: 'info',
  Assigned: 'primary',
  InTransit: 'warning',
  Delivered: 'success',
  Settled: 'settled',
  Cancelled: 'danger',
  // Vehicles
  Available: 'success',
  Reserved: 'primary',
  Maintenance: 'warning',
  OutOfService: 'danger',
  // Reservations
  Active: 'info',
  Released: 'neutral',
  Completed: 'success',
};

/** Coloured pill for any domain status (orders, vehicles, reservations, shipments). */
@Component({
  selector: 'app-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span [class]="'badge badge--' + tone()" [attr.data-status]="status()">{{ label() }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<string>();
  readonly tone = computed<BadgeTone>(() => STATUS_TONES[this.status()] ?? 'neutral');
  readonly label = computed(() => humanize(this.status()));
}
