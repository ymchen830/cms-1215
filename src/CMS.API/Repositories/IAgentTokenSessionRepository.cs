using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAgentTokenSessionRepository
{
    /// <summary>
    /// Replaces every stored row of the session with these rows, in one transaction.
    /// False, with nothing changed: the session already belongs to another user.
    /// </summary>
    Task<bool> ReplaceSessionAsync(string sessionId, string userId, IReadOnlyList<AgentTokenSession> rows);
}
