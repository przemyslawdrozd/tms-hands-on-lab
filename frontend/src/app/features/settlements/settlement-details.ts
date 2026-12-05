import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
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
import { SettlementsService } from '../../core/api/settlements.service';
import { SettlementDto } from '../../core/models';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';

@Component({
  selector: 'app-settlement-details',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, CurrencyPipe, DatePipe, DecimalPipe, Loading, ErrorState],
  templateUrl: './settlement-details.html',
})
export class SettlementDetails {
  private readonly settlementsService = inject(SettlementsService);

  /** Route parameter `:id`. */
  readonly id = input.required<string>();

  readonly settlement = signal<SettlementDto | null>(null);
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
    this.settlementsService.get(id).subscribe({
      next: (settlement) => {
        this.settlement.set(settlement);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(err);
        this.loading.set(false);
      },
    });
  }
}
