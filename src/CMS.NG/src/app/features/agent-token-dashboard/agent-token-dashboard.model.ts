/** Request of POST /api/agent-token-daily/summary: inclusive `yyyy-MM-dd` range (at most 366 days) and optional filters. */
export interface AgentTokenSummaryQuery {
  usageDateFrom: string;
  usageDateTo: string;
  userId?: string | null;
  /** Project contains this keyword. */
  project?: string | null;
  /** The whole model id. */
  model?: string | null;
}

/**
 * Cost rule everywhere: `cost` is the sum of the known costs, null only when every summed session row is unpriced
 * (shown as 未知); `costPartlyUnknown` is true when some, but not all, are unpriced (shown as 部分未知). A zero-filled day has cost 0.
 */
export interface AgentTokenSummaryDay {
  /** `yyyy-MM-dd` (Taipei date). */
  usageDate: string;
  /** Every input token: plain input + cache write + cache read. */
  tokensIn: number;
  tokensOut: number;
  cacheWriteTokens: number;
  cacheReadTokens: number;
  cost: number | null;
  costPartlyUnknown: boolean;
  sessionCount: number;
}

export interface AgentTokenSummaryDayModel {
  usageDate: string;
  model: string;
  tokensIn: number;
  tokensOut: number;
  cost: number | null;
  costPartlyUnknown: boolean;
}

/** A model, project or user over the range; ordered by known cost, unknown-cost groups last. */
export interface AgentTokenSummaryGroup {
  key: string;
  label: string;
  tokensIn: number;
  tokensOut: number;
  cost: number | null;
  costPartlyUnknown: boolean;
}

/** sessionCount 0: the period had no usage (cost 0). sessionCount > 0 with cost null: every cost unknown. */
export interface AgentTokenSummaryTotals {
  tokensIn: number;
  tokensOut: number;
  cacheWriteTokens: number;
  cacheReadTokens: number;
  cost: number | null;
  costPartlyUnknown: boolean;
  sessionCount: number;
  activeDays: number;
}

export interface AgentTokenSummary {
  /** Every day of the range, oldest first. */
  days: AgentTokenSummaryDay[];
  dayModels: AgentTokenSummaryDayModel[];
  byModel: AgentTokenSummaryGroup[];
  byProject: AgentTokenSummaryGroup[];
  byUser: AgentTokenSummaryGroup[];
  totals: AgentTokenSummaryTotals;
  /** The same filters over the same number of days just before the range. */
  previousTotals: AgentTokenSummaryTotals;
}
