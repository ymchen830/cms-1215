using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository; Rows is what the API stored.</summary>
public class FakeAgentTokenSessionRepository : IAgentTokenSessionRepository
{
    private int _nextPkid = 1;

    public List<AgentTokenSession> Rows { get; } = [];

    public Task<bool> ReplaceSessionAsync(string sessionId, string userId, IReadOnlyList<AgentTokenSession> rows)
    {
        // SQL Server compares these columns without regard to case.
        bool SameSession(AgentTokenSession r) => string.Equals(r.SessionId, sessionId, StringComparison.OrdinalIgnoreCase);
        if (Rows.Any(r => SameSession(r) && !string.Equals(r.UserId, userId, StringComparison.OrdinalIgnoreCase)))
        {
            return Task.FromResult(false);
        }

        Rows.RemoveAll(SameSession);
        foreach (var row in rows)
        {
            row.Pkid = _nextPkid++;
            row.ReportedTime = DateTime.Now;
            Rows.Add(row);
        }

        return Task.FromResult(true);
    }
}
