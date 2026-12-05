const pad = (n: number) => String(n).padStart(2, '0');

/** ISO-8601 (UTC) → value for <input type="datetime-local"> in the browser's local time zone. */
export function toDateTimeLocal(iso: string | null | undefined): string {
  if (!iso) {
    return '';
  }
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) {
    return '';
  }
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

/** Value of <input type="datetime-local"> (local time) → ISO-8601 UTC string, or null. */
export function fromDateTimeLocal(value: string | null | undefined): string | null {
  if (!value) {
    return null;
  }
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? null : d.toISOString();
}
