import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { NotificationService } from '../notifications/notification.service';
import { ApiError } from './api-error';

/**
 * Converts every HTTP failure into an {@link ApiError} (parsed ProblemDetails, incl. ruleId).
 * Network failures and 5xx responses are reported globally via a toast; 4xx errors are
 * handled by the calling feature (inline messages / contextual toasts).
 */
export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const notifications = inject(NotificationService);
  return next(req).pipe(
    catchError((error: unknown) => {
      const apiError =
        error instanceof HttpErrorResponse ? ApiError.fromHttpError(error) : ApiError.from(error);
      if (apiError.status === 0 || apiError.status >= 500) {
        notifications.error(apiError.title, apiError.summary);
      }
      return throwError(() => apiError);
    }),
  );
};
