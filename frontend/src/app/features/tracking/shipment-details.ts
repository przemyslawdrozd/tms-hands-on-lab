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
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { ShipmentsService } from '../../core/api/shipments.service';
import {
  AddTrackingEventRequest,
  MANUAL_TRACKING_EVENT_TYPES,
  ManualTrackingEventType,
  ShipmentDto,
  TrackingEventDto,
} from '../../core/models';
import { NotificationService } from '../../core/notifications/notification.service';
import { fromDateTimeLocal } from '../../core/utils/date';
import { applyServerErrors, controlError } from '../../core/utils/form-utils';
import { ApiError } from '../../core/errors/api-error';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { StatusBadge } from '../../shared/components/status-badge';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

@Component({
  selector: 'app-shipment-details',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, DatePipe, Loading, ErrorState, StatusBadge, HumanizePipe],
  templateUrl: './shipment-details.html',
})
export class ShipmentDetails {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly shipmentsService = inject(ShipmentsService);
  private readonly notifications = inject(NotificationService);

  /** Route parameter `:id`. */
  readonly id = input.required<string>();

  readonly eventTypes = MANUAL_TRACKING_EVENT_TYPES;
  readonly shipment = signal<ShipmentDto | null>(null);
  readonly events = signal<TrackingEventDto[]>([]);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);
  readonly savingEvent = signal(false);
  readonly eventError = signal<unknown>(null);
  readonly delivering = signal(false);
  readonly deliverOpen = signal(false);
  readonly deliverError = signal<unknown>(null);

  readonly inTransit = computed(() => this.shipment()?.status === 'InTransit');

  readonly eventForm = this.fb.group({
    eventType: ['LocationUpdated' as ManualTrackingEventType, Validators.required],
    location: ['', [Validators.required, Validators.maxLength(200)]],
    description: ['', [Validators.required, Validators.maxLength(500)]],
    timestamp: [''],
  });

  readonly deliverForm = this.fb.group({
    location: ['', Validators.maxLength(200)],
    description: ['', Validators.maxLength(500)],
  });

  constructor() {
    effect(() => {
      const id = Number(this.id());
      untracked(() => this.load(id));
    });
  }

  private get shipmentId(): number {
    return Number(this.id());
  }

  load(id = this.shipmentId): void {
    this.loading.set(true);
    this.error.set(null);
    forkJoin({
      shipment: this.shipmentsService.get(id),
      events: this.shipmentsService.events(id),
    }).subscribe({
      next: ({ shipment, events }) => {
        this.shipment.set(shipment);
        this.events.set(events);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(err);
        this.loading.set(false);
      },
    });
  }

  fieldError(name: string, label: string): string | null {
    return controlError(this.eventForm.get(name), label);
  }

  addEvent(): void {
    this.eventForm.markAllAsTouched();
    if (this.eventForm.invalid) {
      return;
    }
    const v = this.eventForm.getRawValue();
    const request: AddTrackingEventRequest = {
      eventType: v.eventType,
      location: v.location.trim(),
      description: v.description.trim(),
    };
    const timestamp = fromDateTimeLocal(v.timestamp);
    if (timestamp) {
      request.timestamp = timestamp;
    }
    this.savingEvent.set(true);
    this.eventError.set(null);
    this.shipmentsService.addEvent(this.shipmentId, request).subscribe({
      next: (event) => {
        this.savingEvent.set(false);
        this.eventForm.reset({ eventType: v.eventType, location: '', description: '', timestamp: '' });
        this.notifications.success('Tracking event added', `${event.eventType} at ${event.location}`);
        this.load();
      },
      error: (err: unknown) => {
        this.savingEvent.set(false);
        const apiError = ApiError.from(err);
        applyServerErrors(this.eventForm, apiError);
        this.eventError.set(apiError);
        this.notifications.fromError(apiError, 'Event could not be added');
      },
    });
  }

  deliver(): void {
    const v = this.deliverForm.getRawValue();
    this.delivering.set(true);
    this.deliverError.set(null);
    this.shipmentsService
      .deliver(this.shipmentId, {
        ...(v.location.trim() ? { location: v.location.trim() } : {}),
        ...(v.description.trim() ? { description: v.description.trim() } : {}),
      })
      .subscribe({
        next: (shipment) => {
          this.delivering.set(false);
          this.deliverOpen.set(false);
          this.notifications.success('Shipment delivered', `Order ${shipment.orderNumber} is ready for settlement.`);
          this.load();
        },
        error: (err: unknown) => {
          this.delivering.set(false);
          this.deliverError.set(err);
          this.notifications.fromError(err, 'Delivery failed');
        },
      });
  }
}
