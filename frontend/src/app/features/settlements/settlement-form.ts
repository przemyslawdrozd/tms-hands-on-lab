import { CurrencyPipe, DecimalPipe } from '@angular/common';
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
import { toSignal } from '@angular/core/rxjs-interop';
import {
  FormArray,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TransportOrdersService } from '../../core/api/transport-orders.service';
import { SettlementsService } from '../../core/api/settlements.service';
import { ApiError } from '../../core/errors/api-error';
import { CreateSettlementRequest, TransportOrderDto } from '../../core/models';
import { NotificationService } from '../../core/notifications/notification.service';
import { applyServerErrors, controlError, positiveNumber } from '../../core/utils/form-utils';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';
import { StatusBadge } from '../../shared/components/status-badge';
import { previewSettlement } from './settlement-preview';

/** Settlement form for a Delivered order: /transport-orders/:id/settle. */
@Component({
  selector: 'app-settlement-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, CurrencyPipe, DecimalPipe, Loading, ErrorState, StatusBadge],
  templateUrl: './settlement-form.html',
})
export class SettlementForm {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly ordersService = inject(TransportOrdersService);
  private readonly settlementsService = inject(SettlementsService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);

  /** Route parameter `:id` = transport order id. */
  readonly id = input.required<string>();

  readonly order = signal<TransportOrderDto | null>(null);
  readonly loading = signal(false);
  readonly loadError = signal<unknown>(null);
  readonly saving = signal(false);
  readonly saveError = signal<unknown>(null);

  readonly canSettle = computed(() => this.order()?.status === 'Delivered');

  readonly form = this.fb.group({
    ratePerKm: [null as number | null, positiveNumber],
    additionalCharges: this.fb.array<FormGroup>([]),
  });

  private readonly formValue = toSignal(this.form.valueChanges, {
    initialValue: this.form.getRawValue(),
  });

  readonly preview = computed(() => {
    const value = this.formValue();
    const rate = value.ratePerKm;
    const amounts = (value.additionalCharges ?? []).map((c) =>
      c?.['amount'] === null || c?.['amount'] === '' ? null : Number(c?.['amount']),
    );
    return previewSettlement(
      this.order()?.distanceKm ?? 0,
      rate === null || rate === undefined || (rate as unknown) === '' ? null : Number(rate),
      amounts,
    );
  });

  constructor() {
    effect(() => {
      const id = Number(this.id());
      untracked(() => this.load(id));
    });
  }

  get charges(): FormArray<FormGroup> {
    return this.form.controls.additionalCharges;
  }

  load(id = Number(this.id())): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.ordersService.get(id).subscribe({
      next: (order) => {
        this.order.set(order);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loadError.set(err);
        this.loading.set(false);
      },
    });
  }

  addCharge(): void {
    this.charges.push(
      this.fb.group({
        description: ['', [Validators.required, Validators.maxLength(200)]],
        amount: [null as number | null, [Validators.required, positiveNumber]],
      }),
    );
  }

  removeCharge(index: number): void {
    this.charges.removeAt(index);
  }

  fieldError(path: string, label: string): string | null {
    return controlError(this.form.get(path), label);
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || !this.canSettle()) {
      return;
    }
    const v = this.form.getRawValue();
    const request: CreateSettlementRequest = {
      additionalCharges: v.additionalCharges.map((c) => ({
        description: String(c['description']).trim(),
        amount: Number(c['amount']),
      })),
    };
    if (v.ratePerKm !== null && (v.ratePerKm as unknown) !== '') {
      request.ratePerKm = Number(v.ratePerKm);
    }
    this.saving.set(true);
    this.saveError.set(null);
    this.settlementsService.create(Number(this.id()), request).subscribe({
      next: (settlement) => {
        this.saving.set(false);
        this.notifications.success(
          'Settlement created',
          `${settlement.orderNumber}: total ${settlement.totalCost.toFixed(2)} ${settlement.currency}`,
        );
        void this.router.navigate(['/settlements', settlement.id]);
      },
      error: (err: unknown) => {
        this.saving.set(false);
        const apiError = ApiError.from(err);
        applyServerErrors(this.form, apiError);
        this.saveError.set(apiError);
        this.notifications.fromError(apiError, 'Settlement could not be created');
      },
    });
  }
}

