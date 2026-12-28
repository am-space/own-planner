/** The time zone selected in the weekly review settings, or the browser's when it is missing or not supported. */
export function resolveTimeZone(selected: string | null | undefined): string {
  if (selected) {
    try {
      return new Intl.DateTimeFormat(undefined, { timeZone: selected }).resolvedOptions().timeZone;
    } catch {
      // An unknown name must not prevent the card from opening.
    }
  }
  return Intl.DateTimeFormat().resolvedOptions().timeZone;
}

/** Formats a calendar date, such as a focus date. The day is the same in every time zone. */
export function formatCalendarDate(value: string | null): string | null {
  const match = value?.match(/^(\d{4})-(\d{2})-(\d{2})/);
  if (!match) return value;
  const [, year, month, day] = match.map(Number);
  return new Date(Date.UTC(year, month - 1, day)).toLocaleDateString(undefined, { timeZone: 'UTC' });
}

/** Formats a moment in the given time zone. The API returns UTC, usually without a marker. */
export function formatMoment(value: string | null, timeZone: string): string | null {
  if (!value) return null;
  const date = new Date(/(Z|[+-]\d{2}:?\d{2})$/i.test(value) ? value : `${value}Z`);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString(undefined, { timeZone });
}
