import { Injectable, signal } from '@angular/core';
import { ApiError } from '../errors/api-error';

export type NotificationKind = 'success' | 'info' | 'warning' | 'error';

export interface AppNotification {
  id: number;
  kind: NotificationKind;
  title: string;
  message?: string;
}

const TIMEOUTS: Record<NotificationKind, number> = {
  success: 4000,
  info: 5000,
  warning: 7000,
  error: 8000,
};

/** Toast notifications (rendered by the layout's toast container). */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private nextId = 1;
  private readonly items = signal<AppNotification[]>([]);
  readonly notifications = this.items.asReadonly();

  success(title: string, message?: string): number {
    return this.push('success', title, message);
  }

  info(title: string, message?: string): number {
    return this.push('info', title, message);
  }

  warning(title: string, message?: string): number {
    return this.push('warning', title, message);
  }

  error(title: string, message?: string): number {
    return this.push('error', title, message);
  }

  /** Shows an error toast for any error (ApiError messages include the business rule id). */
  fromError(error: unknown, title = 'Operation failed'): number {
    const apiError = ApiError.from(error);
    return this.error(title, apiError.summary);
  }

  dismiss(id: number): void {
    this.items.update((list) => list.filter((n) => n.id !== id));
  }

  clear(): void {
    this.items.set([]);
  }

  private push(kind: NotificationKind, title: string, message?: string): number {
    const id = this.nextId++;
    this.items.update((list) => [...list, { id, kind, title, message }]);
    setTimeout(() => this.dismiss(id), TIMEOUTS[kind]);
    return id;
  }
}
