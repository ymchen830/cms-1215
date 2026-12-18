using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>
/// In-memory stand-in: tests put the already-summed view rows in Rows (the list) and session rows in Sessions (the
/// dashboard, summed here as the SQL of AgentTokenDailyRepository.SummaryAsync does).
/// </summary>
public class FakeAgentTokenDailyRepository : IAgentTokenDailyRepository
{
    public List<AgentTokenDaily> Rows { get; } = [];

    /// <summary>dbo.AgentTokenSession rows for SummaryAsync.</summary>
    public List<AgentTokenSession> Sessions { get; } = [];

    /// <summary>AppUser.UserName by UserId, for the ByUser labels (the UserId when missing).</summary>
    public Dictionary<string, string> UserNames { get; } = [];

    /// <summary>The previous range SummaryAsync was last asked for.</summary>
    public (DateOnly From, DateOnly To)? LastPreviousRange { get; private set; }

    public Task<IEnumerable<AgentTokenDaily>> QueryAsync(AgentTokenDailyQuery query)
    {
        // SQL Server compares these columns without regard to case.
        const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;
        IEnumerable<AgentTokenDaily> result = Rows;

        if (!string.IsNullOrWhiteSpace(query.UserId))
        {
            result = result.Where(r => string.Equals(r.UserId, query.UserId.Trim(), IgnoreCase));
        }

        if (query.UsageDateFrom.HasValue)
        {
            result = result.Where(r => r.UsageDate >= query.UsageDateFrom.Value);
        }

        if (query.UsageDateTo.HasValue)
        {
            result = result.Where(r => r.UsageDate <= query.UsageDateTo.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Project))
        {
            result = result.Where(r => r.Project.Contains(query.Project.Trim(), IgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Model))
        {
            result = result.Where(r => string.Equals(r.Model, query.Model.Trim(), IgnoreCase));
        }

        return Task.FromResult<IEnumerable<AgentTokenDaily>>(result
            .OrderByDescending(r => r.UsageDate)
            .ThenBy(r => r.UserId)
            .ThenBy(r => r.Project)
            .ThenBy(r => r.Model)
            .ToList());
    }

    public Task<AgentTokenSummaryData> SummaryAsync(AgentTokenSummaryQuery query, DateOnly previousFrom, DateOnly previousTo)
    {
        LastPreviousRange = (previousFrom, previousTo);
        var current = Filter(query.UserId, query.Project, query.Model, query.UsageDateFrom, query.UsageDateTo);
        var previous = Filter(query.UserId, query.Project, query.Model, previousFrom, previousTo);

        return Task.FromResult(new AgentTokenSummaryData
        {
            Days = current.GroupBy(s => s.UsageDate).Select(g => Sum(g) with
            {
                UsageDate = g.Key,
                CacheWriteTokens = g.Sum(s => s.CacheWriteTokens),
                CacheReadTokens = g.Sum(s => s.CacheReadTokens),
                SessionCount = g.Select(s => s.SessionId).Distinct().Count(),
            }).Select(ToRow).ToList(),
            DayModels = current.GroupBy(s => (s.UsageDate, s.Model))
                .Select(g => Sum(g) with { UsageDate = g.Key.UsageDate, Model = g.Key.Model }).Select(ToRow).ToList(),
            ByModel = current.GroupBy(s => s.Model).Select(g => Sum(g) with { Key = g.Key, Label = g.Key }).Select(ToRow).ToList(),
            ByProject = current.GroupBy(s => s.Project).Select(g => Sum(g) with { Key = g.Key, Label = g.Key }).Select(ToRow).ToList(),
            ByUser = current.GroupBy(s => s.UserId)
                .Select(g => Sum(g) with { Key = g.Key, Label = UserNames.GetValueOrDefault(g.Key, g.Key) }).Select(ToRow).ToList(),
            Totals = ToRow(TotalsOf(current)),
            PreviousTotals = ToRow(TotalsOf(previous)),
        });
    }

    private List<AgentTokenSession> Filter(string? userId, string? project, string? model, DateOnly? from, DateOnly? to)
    {
        const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;
        return Sessions.Where(s =>
                (string.IsNullOrWhiteSpace(userId) || string.Equals(s.UserId, userId.Trim(), IgnoreCase))
                && (string.IsNullOrWhiteSpace(project) || s.Project.Contains(project.Trim(), IgnoreCase))
                && (string.IsNullOrWhiteSpace(model) || string.Equals(s.Model, model.Trim(), IgnoreCase))
                && (from is null || s.UsageDate >= from)
                && (to is null || s.UsageDate <= to))
            .ToList();
    }

    private static Raw Sum(IEnumerable<AgentTokenSession> rows)
    {
        var list = rows.ToList();
        var priced = list.Where(s => s.Cost is not null).ToList();
        return new Raw
        {
            TokensIn = list.Sum(s => s.TokensIn),
            TokensOut = list.Sum(s => s.TokensOut),
            Rows = list.Count,
            PricedRows = priced.Count,
            KnownCost = priced.Count == 0 ? null : priced.Sum(s => s.Cost!.Value),
        };
    }

    private static Raw TotalsOf(List<AgentTokenSession> rows) => Sum(rows) with
    {
        CacheWriteTokens = rows.Sum(s => s.CacheWriteTokens),
        CacheReadTokens = rows.Sum(s => s.CacheReadTokens),
        SessionCount = rows.Select(s => s.SessionId).Distinct().Count(),
        ActiveDays = rows.Select(s => s.UsageDate).Distinct().Count(),
    };

    private static AgentTokenSummaryRow ToRow(Raw r) => new()
    {
        UsageDate = r.UsageDate,
        Model = r.Model,
        Key = r.Key,
        Label = r.Label,
        TokensIn = r.TokensIn,
        TokensOut = r.TokensOut,
        CacheWriteTokens = r.CacheWriteTokens,
        CacheReadTokens = r.CacheReadTokens,
        SessionCount = r.SessionCount,
        ActiveDays = r.ActiveDays,
        Rows = r.Rows,
        PricedRows = r.PricedRows,
        KnownCost = r.KnownCost,
    };

    private sealed record Raw
    {
        public DateOnly UsageDate { get; init; }
        public string Model { get; init; } = string.Empty;
        public string Key { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public long TokensIn { get; init; }
        public long TokensOut { get; init; }
        public long CacheWriteTokens { get; init; }
        public long CacheReadTokens { get; init; }
        public int SessionCount { get; init; }
        public int ActiveDays { get; init; }
        public int Rows { get; init; }
        public int PricedRows { get; init; }
        public decimal? KnownCost { get; init; }
    }
}
