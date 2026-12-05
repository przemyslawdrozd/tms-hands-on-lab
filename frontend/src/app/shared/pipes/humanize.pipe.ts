import { Pipe, PipeTransform } from '@angular/core';

/** "InTransit" → "In transit", "OutOfService" → "Out of service". */
export function humanize(value: string | null | undefined): string {
  if (!value) {
    return '';
  }
  const words = value.replace(/([a-z0-9])([A-Z])/g, '$1 $2').split(' ');
  return words.map((w, i) => (i === 0 ? w : w.toLowerCase())).join(' ');
}

@Pipe({ name: 'humanize' })
export class HumanizePipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    return humanize(value);
  }
}
