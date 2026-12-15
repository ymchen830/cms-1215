import { addDays, dayLabel, mondayOf, shortDate, weekDays } from './featured-promo-item-week';

describe('featured-promo-item-week', () => {
  it('mondayOf() returns the Monday of a Monday-Sunday week', () => {
    expect(mondayOf(new Date(2026, 2, 16))).toEqual(new Date(2026, 2, 16)); // Monday
    expect(mondayOf(new Date(2026, 2, 18, 15, 30))).toEqual(new Date(2026, 2, 16)); // Wednesday afternoon
    expect(mondayOf(new Date(2026, 2, 22))).toEqual(new Date(2026, 2, 16)); // Sunday belongs to the same week
    expect(mondayOf(new Date(2026, 2, 23))).toEqual(new Date(2026, 2, 23)); // next Monday
  });

  it('mondayOf() crosses month and year boundaries', () => {
    expect(mondayOf(new Date(2026, 0, 1))).toEqual(new Date(2025, 11, 29));
  });

  it('weekDays() lists Monday to Sunday', () => {
    const days = weekDays(new Date(2026, 2, 30));

    expect(days.length).toBe(7);
    expect(days[0]).toEqual(new Date(2026, 2, 30));
    expect(days[6]).toEqual(new Date(2026, 3, 5));
  });

  it('addDays() moves by whole days', () => {
    expect(addDays(new Date(2026, 2, 16), -7)).toEqual(new Date(2026, 2, 9));
  });

  it('formats the short date and the day label', () => {
    expect(shortDate(new Date(2026, 2, 16))).toBe('3/16');
    expect(dayLabel(new Date(2026, 2, 16))).toBe('3/16 (一)');
    expect(dayLabel(new Date(2026, 2, 22))).toBe('3/22 (日)');
  });
});
