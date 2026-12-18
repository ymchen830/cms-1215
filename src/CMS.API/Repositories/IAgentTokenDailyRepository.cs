using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAgentTokenDailyRepository
{
    /// <summary>Daily usage rows matching the query, newest UsageDate first.</summary>
    Task<IEnumerable<AgentTokenDaily>> QueryAsync(AgentTokenDailyQuery query);

    /// <summary>
    /// The raw aggregates of the Token dashboard for query's range and filters, read from dbo.AgentTokenSession, plus the
    /// totals of previousFrom..previousTo with the same filters. Days and DayModels hold only dates with usage.
    /// </summary>
    Task<AgentTokenSummaryData> SummaryAsync(AgentTokenSummaryQuery query, DateOnly previousFrom, DateOnly previousTo);
}
