import { AgentTokenSummary, AgentTokenSummaryTotals } from './agent-token-dashboard.model';
import {
  cacheHitRate,
  costComparison,
  insights,
  modelColors,
  OTHER_COLOR,
  presetRange,
  previousRange,
  rangeError,
  SERIES_COLORS,
  taipeiToday,
} from './agent-token-insights';

const totals = (over: Partial<AgentTokenSummaryTotals> = {}): AgentTokenSummaryTotals => ({
  tokensIn: 1000,
  tokensOut: 100,
  cacheWriteTokens: 0,
  cacheReadTokens: 500,
  cost: 10,
  costPartlyUnknown: false,
  sessionCount: 3,
  activeDays: 2,
  ...over,
});

const summary = (over: Partial<AgentTokenSummary> = {}): AgentTokenSummary => ({
  days: [
    { usageDate: '2026-12-01', tokensIn: 400, tokensOut: 40, cacheWriteTokens: 0, cacheReadTokens: 200, cost: 2, costPartlyUnknown: false, sessionCount: 1 },
    { usageDate: '2026-12-02', tokensIn: 600, tokensOut: 60, cacheWriteTokens: 0, cacheReadTokens: 300, cost: 8, costPartlyUnknown: false, sessionCount: 2 },
    { usageDate: '2026-12-03', tokensIn: 0, tokensOut: 0, cacheWriteTokens: 0, cacheReadTokens: 0, cost: 0, costPartlyUnknown: false, sessionCount: 0 },
  ],
  dayModels: [],
  byModel: [{ key: 'claude-opus-5-5', label: 'claude-opus-5-5', tokensIn: 1000, tokensOut: 100, cost: 10, costPartlyUnknown: false }],
  byProject: [],
  byUser: [],
  totals: totals(),
  previousTotals: totals({ cost: 8, cacheReadTokens: 400 }),
  ...over,
});

describe('agent-token-insights', () => {
  it('previousRange is the same number of days just before', () => {
    expect(previousRange('2026-12-01', '2026-12-17')).toEqual({ from: '2026-11-14', to: '2026-11-30' });
    expect(previousRange('2026-12-11', '2026-12-17')).toEqual({ from: '2026-12-04', to: '2026-12-10' });
  });

  it('presets follow the Taipei date', () => {
    expect(presetRange('7d', '2026-12-17')).toEqual({ from: '2026-12-11', to: '2026-12-17' });
    expect(presetRange('30d', '2026-12-17')).toEqual({ from: '2026-11-18', to: '2026-12-17' });
    expect(presetRange('month', '2026-12-17')).toEqual({ from: '2026-12-01', to: '2026-12-17' });
    expect(presetRange('lastMonth', '2026-03-05')).toEqual({ from: '2026-02-01', to: '2026-02-28' });
    expect(presetRange('custom', '2026-12-17')).toBeNull();
    // 2026-12-16 17:00 UTC is already 12-17 01:00 in Taipei.
    expect(taipeiToday(Date.UTC(2026, 11, 16, 17))).toBe('2026-12-17');
  });

  it('rangeError matches the API messages', () => {
    expect(rangeError(null, '2026-12-01')).toBe('請選擇開始與結束日期');
    expect(rangeError('2026-12-05', '2026-12-01')).toBe('開始日期不可晚於結束日期');
    expect(rangeError('2025-12-01', '2026-12-02')).toBe('期間最多 366 天');
    expect(rangeError('2025-12-02', '2026-12-02')).toBeNull();
  });

  it('cacheHitRate is null without input', () => {
    expect(cacheHitRate(0, 0)).toBeNull();
    expect(cacheHitRate(50, 200)).toBe(0.25);
  });

  it('names the peak day, the top model, the cache rate and the cost change', () => {
    const list = insights(summary());

    expect(list.length).toBe(4);
    expect(list[0]).toBe('12/2 是費用最高的一天：US$8.00，占區間 80%');
    expect(list[1]).toBe('claude-opus-5-5 占費用 100%');
    expect(list[2]).toBe('快取命中率 50%，比前期高 10 個百分點');
    expect(list[3]).toBe('總費用比前期增加 25%');
  });

  it('says when the previous period had no usage, or an unknown cost', () => {
    expect(insights(summary({ previousTotals: totals({ sessionCount: 0, cost: 0 }) }))).toContain('前一期沒有用量');
    expect(insights(summary({ previousTotals: totals({ cost: null }) }))).toContain('前一期費用未知，無法比較');
    expect(costComparison(totals(), totals({ cost: null }))).toEqual({ kind: 'previousUnknown' });
  });

  it('marks partly unknown costs', () => {
    const list = insights(summary({ totals: totals({ costPartlyUnknown: true }) }));

    expect(list[0]).toContain('（部分費用未知）');
    expect(list[3]).toContain('（部分費用未知）');
  });

  it('gives a model the same color whatever other models are shown', () => {
    const one = modelColors(['claude-opus-5-5']);
    const many = modelColors(['claude-haiku-5-5', 'claude-opus-5-5', 'claude-sonnet-5-5']);

    expect(one.get('claude-opus-5-5')).toBe(SERIES_COLORS[0]);
    expect(many.get('claude-opus-5-5')).toBe(SERIES_COLORS[0]);
    expect(many.get('claude-haiku-5-5')).toBe(SERIES_COLORS[2]);
    const lots = modelColors(Array.from({ length: 9 }, (_, i) => 'm' + i));
    expect(lots.get('m8')).toBe(OTHER_COLOR);
  });
});
