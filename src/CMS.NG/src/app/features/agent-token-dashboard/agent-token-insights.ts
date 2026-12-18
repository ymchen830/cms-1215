import { AgentTokenSummary, AgentTokenSummaryTotals } from './agent-token-dashboard.model';

/** The ranges the period buttons offer. */
export type PeriodPreset = '7d' | '30d' | 'month' | 'lastMonth' | 'custom';

export interface DateRange {
  from: string;
  to: string;
}

/** The longest range the API accepts. */
export const MAX_DAYS = 366;

const DAY_MS = 86_400_000;
const TAIPEI_OFFSET_MS = 8 * 3_600_000;

/** Today's `yyyy-MM-dd` in Taipei (UTC+8, no daylight saving), whatever the browser's time zone. */
export function taipeiToday(now: number = Date.now()): string {
  return new Date(now + TAIPEI_OFFSET_MS).toISOString().slice(0, 10);
}

/** `yyyy-MM-dd` plus days (calendar arithmetic, no time zone involved). */
export function addDays(date: string, days: number): string {
  return new Date(Date.parse(date + 'T00:00:00Z') + days * DAY_MS).toISOString().slice(0, 10);
}

/** Days from..to, both included. */
export function dayCount(from: string, to: string): number {
  return Math.round((Date.parse(to + 'T00:00:00Z') - Date.parse(from + 'T00:00:00Z')) / DAY_MS) + 1;
}

/** The range of a preset on the Taipei date today; null for custom. */
export function presetRange(preset: PeriodPreset, today: string): DateRange | null {
  switch (preset) {
    case '7d':
      return { from: addDays(today, -6), to: today };
    case '30d':
      return { from: addDays(today, -29), to: today };
    case 'month':
      return { from: today.slice(0, 8) + '01', to: today };
    case 'lastMonth': {
      const lastDay = addDays(today.slice(0, 8) + '01', -1);
      return { from: lastDay.slice(0, 8) + '01', to: lastDay };
    }
    default:
      return null;
  }
}

/** The same number of days just before from..to, as the API computes PreviousTotals (12-01..12-17 → 11-14..11-30). */
export function previousRange(from: string, to: string): DateRange {
  const previousTo = addDays(from, -1);
  return { from: addDays(previousTo, -(dayCount(from, to) - 1)), to: previousTo };
}

/** Why a custom range cannot be searched, or null when it can. */
export function rangeError(from: string | null, to: string | null): string | null {
  if (!from || !to) return '請選擇開始與結束日期';
  if (from > to) return '開始日期不可晚於結束日期';
  if (dayCount(from, to) > MAX_DAYS) return `期間最多 ${MAX_DAYS} 天`;
  return null;
}

/** Share of input tokens read from the cache (0–1); null when there was no input. */
export function cacheHitRate(cacheReadTokens: number, tokensIn: number): number | null {
  return tokensIn > 0 ? cacheReadTokens / tokensIn : null;
}

/** "12/16" */
export function shortDate(date: string): string {
  return `${Number(date.slice(5, 7))}/${Number(date.slice(8, 10))}`;
}

const WEEKDAYS = ['日', '一', '二', '三', '四', '五', '六'];

export function weekday(date: string): string {
  return WEEKDAYS[new Date(date + 'T00:00:00Z').getUTCDay()];
}

/** 4,210,000 → "4.2M"; below 1,000 the number itself. */
export function compactNumber(n: number): string {
  if (Math.abs(n) >= 1e9) return (n / 1e9).toFixed(1) + 'B';
  if (Math.abs(n) >= 1e6) return (n / 1e6).toFixed(1) + 'M';
  if (Math.abs(n) >= 1e3) return (n / 1e3).toFixed(1) + 'K';
  return String(n);
}

const usd = (n: number) => 'US$' + n.toFixed(2);
const percent = (ratio: number) => Math.round(ratio * 100) + '%';

/** How this period compares with the previous one, for a KPI or an insight. */
export type Comparison =
  | { kind: 'change'; ratio: number; partlyUnknown: boolean }
  | { kind: 'noPrevious' }
  | { kind: 'previousUnknown' }
  | { kind: 'none' };

/** The cost change against the previous period, following the Totals rules (sessionCount 0 / cost null). */
export function costComparison(current: AgentTokenSummaryTotals, previous: AgentTokenSummaryTotals): Comparison {
  if (previous.sessionCount === 0) return { kind: 'noPrevious' };
  if (previous.cost === null) return { kind: 'previousUnknown' };
  if (current.cost === null || previous.cost === 0) return { kind: 'none' };
  return {
    kind: 'change',
    ratio: (current.cost - previous.cost) / previous.cost,
    partlyUnknown: current.costPartlyUnknown || previous.costPartlyUnknown,
  };
}

/** The total-token change against the previous period. */
export function tokenComparison(current: AgentTokenSummaryTotals, previous: AgentTokenSummaryTotals): Comparison {
  if (previous.sessionCount === 0) return { kind: 'noPrevious' };
  const before = previous.tokensIn + previous.tokensOut;
  if (before === 0) return { kind: 'none' };
  return { kind: 'change', ratio: (current.tokensIn + current.tokensOut - before) / before, partlyUnknown: false };
}

/** Up to four plain-language findings, the most useful first. */
export function insights(summary: AgentTokenSummary): string[] {
  const out: string[] = [];
  const { totals, previousTotals: previous } = summary;
  const partlySuffix = '（部分費用未知）';

  // 1. The day with the highest known cost.
  if (totals.cost !== null && totals.cost > 0) {
    const peak = summary.days.reduce((best, d) => ((d.cost ?? 0) > (best.cost ?? 0) ? d : best), summary.days[0]);
    if (peak && (peak.cost ?? 0) > 0) {
      out.push(`${shortDate(peak.usageDate)} 是費用最高的一天：${usd(peak.cost ?? 0)}，占區間 ${percent((peak.cost ?? 0) / totals.cost)}` +
        (totals.costPartlyUnknown ? partlySuffix : ''));
    }
  }

  // 2. The model with the highest known cost.
  const priced = summary.byModel.filter((g) => g.cost !== null && g.cost > 0);
  if (priced.length && totals.cost) {
    const anyUnknown = summary.byModel.some((g) => g.cost === null || g.costPartlyUnknown);
    out.push(`${priced[0].label} 占費用 ${percent((priced[0].cost ?? 0) / totals.cost)}` + (anyUnknown ? partlySuffix : ''));
  }

  // 3. The cache hit rate, against the previous period when it had input.
  const rate = cacheHitRate(totals.cacheReadTokens, totals.tokensIn);
  if (rate !== null) {
    const before = previous.sessionCount > 0 ? cacheHitRate(previous.cacheReadTokens, previous.tokensIn) : null;
    if (before === null) {
      out.push(`快取命中率 ${percent(rate)}`);
    } else {
      const points = Math.round((rate - before) * 100);
      out.push(points === 0
        ? `快取命中率 ${percent(rate)}，和前期相同`
        : `快取命中率 ${percent(rate)}，比前期${points > 0 ? '高' : '低'} ${Math.abs(points)} 個百分點`);
    }
  }

  // 4. The cost against the previous period.
  if (totals.sessionCount > 0) {
    const c = costComparison(totals, previous);
    if (c.kind === 'noPrevious') out.push('前一期沒有用量');
    else if (c.kind === 'previousUnknown') out.push('前一期費用未知，無法比較');
    else if (c.kind === 'change') {
      const pct = Math.round(Math.abs(c.ratio) * 100);
      out.push((pct === 0 ? '總費用和前期持平' : `總費用比前期${c.ratio > 0 ? '增加' : '減少'} ${pct}%`) +
        (c.partlyUnknown ? partlySuffix : ''));
    }
  }

  // 5. Days without usage.
  const idle = summary.days.filter((d) => d.sessionCount === 0).length;
  if (idle > 0 && totals.sessionCount > 0) out.push(`區間內有 ${idle} 天沒有用量`);

  return out.slice(0, 4);
}

/**
 * Model colors: the validated default categorical palette (dataviz skill, light surface), assigned by model family so a
 * model keeps its color whatever the filters. Unknown families take the next free slot in name order; past the
 * seventh slot they fold into 其他 (gray).
 */
export const SERIES_COLORS = ['#257de0', '#f47230', '#00b894', '#f2a600', '#ee7fac', '#008a17', '#6a4ce2'];
export const OTHER_COLOR = '#9c9c9c';
export const OTHER_LABEL = '其他';
const FAMILY_SLOTS: [RegExp, number][] = [
  [/opus/i, 0],
  [/sonnet/i, 1],
  [/haiku/i, 2],
  [/fable/i, 3],
];

/** model id → color, or OTHER_COLOR for a model folded into 其他. */
export function modelColors(models: string[]): Map<string, string> {
  const colors = new Map<string, string>();
  const used = new Set<number>();
  const rest: string[] = [];
  for (const model of [...new Set(models)].sort()) {
    const family = FAMILY_SLOTS.find(([re, slot]) => re.test(model) && !used.has(slot));
    if (family) {
      colors.set(model, SERIES_COLORS[family[1]]);
      used.add(family[1]);
    } else {
      rest.push(model);
    }
  }
  let slot = 0;
  for (const model of rest) {
    while (used.has(slot)) slot++;
    colors.set(model, slot < SERIES_COLORS.length ? SERIES_COLORS[slot] : OTHER_COLOR);
    used.add(slot);
  }
  return colors;
}
