import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { ApiError } from '../../core/errors/api-error';

/** Displays an API error (ProblemDetails: title, detail, ruleId, field errors) with optional retry. */
@Component({
  selector: 'app-error-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (apiError(); as e) {
      <div class="alert alert--danger" role="alert">
        <div class="alert__body">
          <strong class="alert__title">{{ heading() || e.title }}</strong>
          @if (e.ruleId) {
            <span class="rule-tag" title="Business rule">{{ e.ruleId }}</span>
          }
          @if (e.detail && e.detail !== (heading() || e.title)) {
            <p class="alert__text">{{ e.detail }}</p>
          }
          @if (e.fieldMessages.length) {
            <ul class="alert__list">
              @for (m of e.fieldMessages; track $index) {
                <li>{{ m }}</li>
              }
            </ul>
          }
        </div>
        @if (retryable()) {
          <button type="button" class="btn btn--secondary btn--sm" (click)="retry.emit()">Retry</button>
        }
      </div>
    }
  `,
})
export class ErrorState {
  readonly error = input<unknown>(null);
  readonly heading = input<string>('');
  readonly retryable = input(false);
  readonly retry = output<void>();
  readonly apiError = computed(() => (this.error() ? ApiError.from(this.error()) : null));
}
