import { formatDate, parseDate } from './course-date';

describe('course-date', () => {
  it('parses yyyy-MM-dd as a local date without a timezone shift', () => {
    const d = parseDate('2026-03-05')!;
    expect([d.getFullYear(), d.getMonth(), d.getDate()]).toEqual([2026, 2, 5]);
  });

  it('returns null for empty or invalid input', () => {
    expect(parseDate(null)).toBeNull();
    expect(parseDate('')).toBeNull();
    expect(parseDate('abc')).toBeNull();
    expect(formatDate(null)).toBeNull();
  });

  it('formats a Date as zero-padded yyyy-MM-dd', () => {
    expect(formatDate(new Date(2026, 0, 9))).toBe('2026-01-09');
  });

  it('round-trips', () => {
    expect(formatDate(parseDate('2026-12-31'))).toBe('2026-12-31');
  });
});
