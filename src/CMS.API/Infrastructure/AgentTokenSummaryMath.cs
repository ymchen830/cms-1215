using CMS.API.Models;

namespace CMS.API.Infrastructure;

/// <summary>
/// The Token dashboard rules that do not need the database: the cost rule, the zero-filled day series, the previous period
/// and the group order. Pure functions, so the endpoint tests and these rules agree whatever the repository is.
/// </summary>
public static class AgentTokenSummaryMath
{
    /// <summary>The longest range the summary accepts, in days.</summary>
    public const int MaxDays = 366;

    /// <summary>
    /// The cost of an aggregate of rows session rows, pricedRows of them priced, whose known costs sum to knownCost:
    /// no rows → 0; all priced → the sum; some priced → the sum, partly unknown; none priced → null (unknown).
    /// </summary>
    public static (decimal? Cost, bool PartlyUnknown) Cost(int rows, int pricedRows, decimal? knownCost)
    {
        if (rows == 0) return (0m, false);
        if (pricedRows == 0) return (null, false);
        return (knownCost ?? 0m, pricedRows < rows);
    }

    /// <summary>The same number of days just before from..to (inclusive), e.g. 12-11..12-17 → 12-04..12-10.</summary>
    public static (DateOnly From, DateOnly To) PreviousRange(DateOnly from, DateOnly to)
    {
        var days = to.DayNumber - from.DayNumber + 1;
        var previousTo = from.AddDays(-1);
        return (previousTo.AddDays(-(days - 1)), previousTo);
    }

    /// <summary>One entry per day from..to, oldest first; a day without a row is all zeros with Cost 0.</summary>
    public static List<AgentTokenSummaryDay> FillDays(DateOnly from, DateOnly to, IEnumerable<AgentTokenSummaryRow> rows)
    {
        var byDate = rows.ToDictionary(r => r.UsageDate);
        var days = new List<AgentTokenSummaryDay>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (!byDate.TryGetValue(date, out var r))
            {
                days.Add(new AgentTokenSummaryDay { UsageDate = date, Cost = 0m });
                continue;
            }

            var (cost, partly) = Cost(r.Rows, r.PricedRows, r.KnownCost);
            days.Add(new AgentTokenSummaryDay
            {
                UsageDate = date,
                TokensIn = r.TokensIn,
                TokensOut = r.TokensOut,
                CacheWriteTokens = r.CacheWriteTokens,
                CacheReadTokens = r.CacheReadTokens,
                Cost = cost,
                CostPartlyUnknown = partly,
                SessionCount = r.SessionCount,
            });
        }

        return days;
    }

    /// <summary>
    /// Groups ordered by known cost (highest first), groups with an unknown cost after every priced one, then by total
    /// tokens (highest first), then by Key.
    /// </summary>
    public static List<AgentTokenSummaryGroup> Groups(IEnumerable<AgentTokenSummaryRow> rows) =>
        rows.Select(r =>
            {
                var (cost, partly) = Cost(r.Rows, r.PricedRows, r.KnownCost);
                return new AgentTokenSummaryGroup
                {
                    Key = r.Key,
                    Label = r.Label,
                    TokensIn = r.TokensIn,
                    TokensOut = r.TokensOut,
                    Cost = cost,
                    CostPartlyUnknown = partly,
                };
            })
            .OrderBy(g => g.Cost is null)
            .ThenByDescending(g => g.Cost ?? 0m)
            .ThenByDescending(g => g.TokensIn + g.TokensOut)
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .ToList();

    public static AgentTokenSummaryTotals Totals(AgentTokenSummaryRow r)
    {
        var (cost, partly) = Cost(r.Rows, r.PricedRows, r.KnownCost);
        return new AgentTokenSummaryTotals
        {
            TokensIn = r.TokensIn,
            TokensOut = r.TokensOut,
            CacheWriteTokens = r.CacheWriteTokens,
            CacheReadTokens = r.CacheReadTokens,
            Cost = cost,
            CostPartlyUnknown = partly,
            SessionCount = r.SessionCount,
            ActiveDays = r.ActiveDays,
        };
    }

    /// <summary>The response for from..to from what the repository read.</summary>
    public static AgentTokenSummary Build(DateOnly from, DateOnly to, AgentTokenSummaryData data) => new()
    {
        Days = FillDays(from, to, data.Days),
        DayModels = data.DayModels
            .OrderBy(r => r.UsageDate)
            .ThenBy(r => r.Model, StringComparer.Ordinal)
            .Select(r =>
            {
                var (cost, partly) = Cost(r.Rows, r.PricedRows, r.KnownCost);
                return new AgentTokenSummaryDayModel
                {
                    UsageDate = r.UsageDate,
                    Model = r.Model,
                    TokensIn = r.TokensIn,
                    TokensOut = r.TokensOut,
                    Cost = cost,
                    CostPartlyUnknown = partly,
                };
            })
            .ToList(),
        ByModel = Groups(data.ByModel),
        ByProject = Groups(data.ByProject),
        ByUser = Groups(data.ByUser),
        Totals = Totals(data.Totals),
        PreviousTotals = Totals(data.PreviousTotals),
    };
}
