/** Response model (dbo.vw_AgentTokenDaily): one user's tokens on one Taipei date, project and model. */
export interface AgentTokenDaily {
  userId: string;
  userName: string;
  /** `yyyy-MM-dd` (Taipei date). */
  usageDate: string;
  project: string;
  /** Full model id, e.g. `claude-opus-5-5`. */
  model: string;
  /** Every input token: plain input + cache write + cache read. */
  tokensIn: number;
  tokensOut: number;
  cacheWriteTokens: number;
  cacheReadTokens: number;
  /** USD; null when the price of any summed session row is unknown (shown as —, never as 0). */
  cost: number | null;
}

/** Search DTO. */
export interface AgentTokenDailyQuery {
  userId?: string | null;
  /** Inclusive `yyyy-MM-dd` range. */
  usageDateFrom?: string | null;
  usageDateTo?: string | null;
  /** Project contains this keyword. */
  project?: string | null;
  /** The whole model id. */
  model?: string | null;
}
