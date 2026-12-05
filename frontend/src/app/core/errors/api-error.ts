import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from '../models';

const DEFAULT_TITLES: Record<number, string> = {
  0: 'Network error',
  400: 'Validation failed',
  404: 'Not found',
  409: 'Business rule violation',
  500: 'Server error',
};

/** Normalised API error. Produced by the HTTP error interceptor from ProblemDetails responses. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly title: string,
    readonly detail: string | null = null,
    readonly ruleId: string | null = null,
    readonly fieldErrors: Record<string, string[]> = {},
    readonly traceId: string | null = null,
  ) {
    super(detail ?? title);
    this.name = 'ApiError';
  }

  get isValidation(): boolean {
    return this.status === 400;
  }

  get isConflict(): boolean {
    return this.status === 409;
  }

  /** Flattened field error messages, e.g. "cargoWeightKg: must be greater than 0". */
  get fieldMessages(): string[] {
    return Object.entries(this.fieldErrors).flatMap(([field, messages]) =>
      messages.map((m) => (field ? `${field}: ${m}` : m)),
    );
  }

  /** One-line, user facing summary including the business rule id when present. */
  get summary(): string {
    const text = this.detail ?? this.title;
    return this.ruleId ? `${text} (${this.ruleId})` : text;
  }

  static fromHttpError(error: HttpErrorResponse): ApiError {
    if (error.status === 0) {
      return new ApiError(
        0,
        DEFAULT_TITLES[0],
        'The TMS API could not be reached. Make sure the backend is running.',
      );
    }
    const problem = parseProblem(error.error);
    const fallbackTitle =
      DEFAULT_TITLES[error.status] ?? (error.status >= 500 ? DEFAULT_TITLES[500] : 'Request failed');
    const detail =
      problem?.detail ?? (typeof error.error === 'string' && error.error ? error.error : null);
    return new ApiError(
      error.status,
      problem?.title ?? fallbackTitle,
      detail ?? (problem ? null : error.message || null),
      problem?.ruleId ?? null,
      problem?.errors ?? {},
      problem?.traceId ?? null,
    );
  }

  static from(error: unknown): ApiError {
    if (error instanceof ApiError) {
      return error;
    }
    if (error instanceof HttpErrorResponse) {
      return ApiError.fromHttpError(error);
    }
    const message = error instanceof Error ? error.message : String(error ?? 'Unknown error');
    return new ApiError(-1, 'Unexpected error', message);
  }
}

function parseProblem(body: unknown): ProblemDetails | null {
  let value = body;
  if (typeof value === 'string') {
    try {
      value = JSON.parse(value);
    } catch {
      return null;
    }
  }
  if (value && typeof value === 'object' && ('title' in value || 'detail' in value || 'errors' in value)) {
    return value as ProblemDetails;
  }
  return null;
}
