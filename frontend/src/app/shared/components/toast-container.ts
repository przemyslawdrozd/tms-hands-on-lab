import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NotificationService } from '../../core/notifications/notification.service';

@Component({
  selector: 'app-toast-container',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="toasts" aria-live="polite" aria-atomic="false">
      @for (n of notifications.notifications(); track n.id) {
        <div
          [class]="'toast toast--' + n.kind"
          [attr.role]="n.kind === 'error' ? 'alert' : 'status'"
        >
          <div class="toast__content">
            <strong class="toast__title">{{ n.title }}</strong>
            @if (n.message) {
              <span class="toast__message">{{ n.message }}</span>
            }
          </div>
          <button
            type="button"
            class="toast__close"
            aria-label="Dismiss notification"
            (click)="notifications.dismiss(n.id)"
          >
            ×
          </button>
        </div>
      }
    </div>
  `,
})
export class ToastContainer {
  protected readonly notifications = inject(NotificationService);
}
