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
  /** USD: the sum of the known costs; null only when every summed session row is unpriced (shown as —, never as 0). */
  cost: number | null;
  /** True when some, but not all, summed session rows are unpriced: cost covers only the priced ones (shown as 部分未知). */
  costPartlyUnknown: boolean;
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
