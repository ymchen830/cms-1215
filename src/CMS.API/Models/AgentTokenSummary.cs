namespace CMS.API.Models;

/// <summary>
/// The Token dashboard: every day of the range (zero-filled), day × model subtotals, groups and the totals of this and the
/// previous period. Cost rule everywhere: Cost is the sum of the known costs, null only when every summed row is unpriced;
/// CostPartlyUnknown is true when some, but not all, rows are unpriced. A zero-filled day has Cost 0.
/// </summary>
public class AgentTokenSummary
{
    /// <summary>One entry per day from UsageDateFrom to UsageDateTo, oldest first.</summary>
    public List<AgentTokenSummaryDay> Days { get; set; } = [];

    /// <summary>Date × model subtotals of the days with usage, for the stacked chart.</summary>
    public List<AgentTokenSummaryDayModel> DayModels { get; set; } = [];

    public List<AgentTokenSummaryGroup> ByModel { get; set; } = [];
    public List<AgentTokenSummaryGroup> ByProject { get; set; } = [];
    public List<AgentTokenSummaryGroup> ByUser { get; set; } = [];

    public AgentTokenSummaryTotals Totals { get; set; } = new();

    /// <summary>The same filters over the days just before the range, as many as the range has.</summary>
    public AgentTokenSummaryTotals PreviousTotals { get; set; } = new();
}

public class AgentTokenSummaryDay
{
    public DateOnly UsageDate { get; set; }
    public long TokensIn { get; set; }
    public long TokensOut { get; set; }
    public long CacheWriteTokens { get; set; }
    public long CacheReadTokens { get; set; }
    public decimal? Cost { get; set; }
    public bool CostPartlyUnknown { get; set; }
    public int SessionCount { get; set; }
}

public class AgentTokenSummaryDayModel
{
    public DateOnly UsageDate { get; set; }
    public string Model { get; set; } = string.Empty;
    public long TokensIn { get; set; }
    public long TokensOut { get; set; }
    public decimal? Cost { get; set; }
    public bool CostPartlyUnknown { get; set; }
}

/// <summary>A model, project or user over the whole range. Key is the model id, project or UserId; Label is what to show.</summary>
public class AgentTokenSummaryGroup
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public long TokensIn { get; set; }
    public long TokensOut { get; set; }
    public decimal? Cost { get; set; }
    public bool CostPartlyUnknown { get; set; }
}

/// <summary>SessionCount 0 means the period had no usage (Cost 0); SessionCount above 0 with Cost null means every cost is unknown.</summary>
public class AgentTokenSummaryTotals
{
    public long TokensIn { get; set; }
    public long TokensOut { get; set; }
    public long CacheWriteTokens { get; set; }
    public long CacheReadTokens { get; set; }
    public decimal? Cost { get; set; }
    public bool CostPartlyUnknown { get; set; }
    public int SessionCount { get; set; }
    public int ActiveDays { get; set; }
}

/// <summary>
/// One aggregate as the repository reads it, before the cost rule and zero-fill: Rows and PricedRows count the summed
/// session rows and those with a cost, KnownCost sums the known costs (null when none). Fields a result set lacks stay default.
/// </summary>
public class AgentTokenSummaryRow
{
    public DateOnly UsageDate { get; set; }
    public string Model { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public long TokensIn { get; set; }
    public long TokensOut { get; set; }
    public long CacheWriteTokens { get; set; }
    public long CacheReadTokens { get; set; }
    public int SessionCount { get; set; }
    public int ActiveDays { get; set; }
    public int Rows { get; set; }
    public int PricedRows { get; set; }
    public decimal? KnownCost { get; set; }
}

/// <summary>What IAgentTokenDailyRepository.SummaryAsync reads: the raw aggregates of the range and the previous period's totals.</summary>
public class AgentTokenSummaryData
{
    public List<AgentTokenSummaryRow> Days { get; set; } = [];
    public List<AgentTokenSummaryRow> DayModels { get; set; } = [];
    public List<AgentTokenSummaryRow> ByModel { get; set; } = [];
    public List<AgentTokenSummaryRow> ByProject { get; set; } = [];
    public List<AgentTokenSummaryRow> ByUser { get; set; } = [];
    public AgentTokenSummaryRow Totals { get; set; } = new();
    public AgentTokenSummaryRow PreviousTotals { get; set; } = new();
}
