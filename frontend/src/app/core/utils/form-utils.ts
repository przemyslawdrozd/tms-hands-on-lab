import { AbstractControl, FormGroup, ValidationErrors, ValidatorFn } from '@angular/forms';
import { ApiError } from '../errors/api-error';

/** Value must be a number strictly greater than zero (BR-009). Empty values are left to `required`. */
export const positiveNumber: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value;
  if (value === null || value === undefined || value === '') {
    return null;
  }
  const n = Number(value);
  return Number.isFinite(n) && n > 0 ? null : { positive: true };
};

/** Group validator: `endKey` must be strictly after `startKey` (BR-008). Sets error on the group. */
export function dateAfter(startKey: string, endKey: string, errorKey = 'dateOrder'): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null => {
    const start = group.get(startKey)?.value;
    const end = group.get(endKey)?.value;
    if (!start || !end) {
      return null;
    }
    const s = new Date(start).getTime();
    const e = new Date(end).getTime();
    if (Number.isNaN(s) || Number.isNaN(e)) {
      return null;
    }
    return e > s ? null : { [errorKey]: true };
  };
}

const MESSAGES: Record<string, (label: string, err: unknown) => string> = {
  required: (label) => `${label} is required.`,
  positive: (label) => `${label} must be greater than 0.`,
  min: (label, err) => `${label} must be at least ${(err as { min: number }).min}.`,
  maxlength: (label, err) =>
    `${label} must be at most ${(err as { requiredLength: number }).requiredLength} characters.`,
  server: (_label, err) => String(err),
};

/** Returns the first validation message of a touched/dirty control, or null. */
export function controlError(control: AbstractControl | null, label: string): string | null {
  if (!control || !control.errors || !(control.touched || control.dirty)) {
    return null;
  }
  for (const [key, value] of Object.entries(control.errors)) {
    const factory = MESSAGES[key];
    if (factory) {
      return factory(label, value);
    }
  }
  return `${label} is invalid.`;
}

/**
 * Applies ProblemDetails field errors to matching form controls (error key `server`).
 * Keys such as "CargoWeightKg", "$.cargoWeightKg" or "request.cargoWeightKg" are normalised.
 * Returns true when at least one control was matched.
 */
export function applyServerErrors(form: FormGroup, error: ApiError): boolean {
  let matched = false;
  for (const [rawKey, messages] of Object.entries(error.fieldErrors)) {
    const key = normalizeFieldKey(rawKey);
    const control = key ? form.get(key) : null;
    if (control && messages.length) {
      control.setErrors({ ...(control.errors ?? {}), server: messages[0] });
      control.markAsTouched();
      matched = true;
    }
  }
  return matched;
}

export function normalizeFieldKey(rawKey: string): string {
  const last = rawKey.replace(/^\$\./, '').split('.').pop() ?? '';
  return last ? last.charAt(0).toLowerCase() + last.slice(1) : '';
}

/** Convenience to check a FormGroup-level error once the related control has been touched. */
export function groupError(group: FormGroup, errorKey: string, touchedControl: string): boolean {
  const control = group.get(touchedControl);
  return !!group.errors?.[errorKey] && !!control && (control.touched || control.dirty);
}
