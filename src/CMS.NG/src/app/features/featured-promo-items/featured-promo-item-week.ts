const WEEKDAYS = ['日', '一', '二', '三', '四', '五', '六'];

/** Local-midnight Date `days` days after `date`. */
export function addDays(date: Date, days: number): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate() + days);
}

/** Monday (local midnight) of the Monday-Sunday week containing `date`. */
export function mondayOf(date: Date): Date {
  return addDays(date, -((date.getDay() + 6) % 7));
}

/** The seven days, Monday to Sunday, of the week starting on `monday`. */
export function weekDays(monday: Date): Date[] {
  return Array.from({ length: 7 }, (_, i) => addDays(monday, i));
}

/** `3/16`. */
export function shortDate(date: Date): string {
  return `${date.getMonth() + 1}/${date.getDate()}`;
}

/** `2026/3/16 -- 3/22`; the year is repeated when the week crosses into the next one. */
export function weekLabel(monday: Date): string {
  const sunday = addDays(monday, 6);
  const endYear = sunday.getFullYear() === monday.getFullYear() ? '' : `${sunday.getFullYear()}/`;
  return `${monday.getFullYear()}/${shortDate(monday)} -- ${endYear}${shortDate(sunday)}`;
}

/** `3/16 (一)`. */
export function dayLabel(date: Date): string {
  return `${shortDate(date)} (${WEEKDAYS[date.getDay()]})`;
}
