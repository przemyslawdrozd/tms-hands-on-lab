import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SettlementsService } from '../../core/api/settlements.service';
import { SettlementDto } from '../../core/models';
import { roundMoney } from '../../core/utils/money';
import { ErrorState } from '../../shared/components/error-state';
import { Loading } from '../../shared/components/loading';

@Component({
  selector: 'app-settlement-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, CurrencyPipe, DatePipe, DecimalPipe, Loading, ErrorState],
  templateUrl: './settlement-list.html',
})
export class SettlementList implements OnInit {
  private readonly settlementsService = inject(SettlementsService);

  readonly settlements = signal<SettlementDto[]>([]);
  readonly loading = signal(false);
  readonly error = signal<unknown>(null);

  readonly total = computed(() =>
    roundMoney(this.settlements().reduce((sum, s) => sum + s.totalCost, 0)),
  );

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.settlementsService.list().subscribe({
      next: (settlements) => {
        this.settlements.set(settlements);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(err);
        this.loading.set(false);
      },
    });
  }
}
