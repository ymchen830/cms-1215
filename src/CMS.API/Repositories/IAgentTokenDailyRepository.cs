using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAgentTokenDailyRepository
{
    /// <summary>Daily usage rows matching the query, newest UsageDate first.</summary>
    Task<IEnumerable<AgentTokenDaily>> QueryAsync(AgentTokenDailyQuery query);
}
