using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the view: tests put the already-summed daily rows in Rows.</summary>
public class FakeAgentTokenDailyRepository : IAgentTokenDailyRepository
{
    public List<AgentTokenDaily> Rows { get; } = [];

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
}
