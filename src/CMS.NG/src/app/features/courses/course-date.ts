/** Converts a `yyyy-MM-dd` string to a local-midnight Date (no timezone shift); null for empty/invalid input. */
export function parseDate(value: string | null | undefined): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value ?? '');
  if (!match) {
    return null;
  }
  return new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
}

/** Converts a Date to `yyyy-MM-dd` using its local calendar day; null for null. */
export function formatDate(value: Date | null | undefined): string | null {
  if (!value) {
    return null;
  }
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${value.getFullYear()}-${pad(value.getMonth() + 1)}-${pad(value.getDate())}`;
}
