using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

/// <summary>
/// Rows are written by the SessionEnd hook, which has no signed-in CMS user, so they are not row-audited.
/// </summary>
public class AgentTokenSessionRepository(IDbConnectionFactory connectionFactory) : IAgentTokenSessionRepository
{
    public async Task<bool> ReplaceSessionAsync(string sessionId, string userId, IReadOnlyList<AgentTokenSession> rows)
    {
        // Locks the session's rows, or the gap where they would go, until the commit: two reports of one session, or
        // one new session id sent by two users at once, are written one after the other. UQ_AgentTokenSession starts
        // with SessionId, so this is a seek on it.
        const string ownerSql = """
            SELECT TOP (1) UserId
            FROM dbo.AgentTokenSession WITH (UPDLOCK, HOLDLOCK)
            WHERE SessionId = @SessionId;
            """;
        const string deleteSql = "DELETE FROM dbo.AgentTokenSession WHERE SessionId = @SessionId;";
        const string insertSql = """
            INSERT INTO dbo.AgentTokenSession
                (SessionId, UserId, UsageDate, Project, Model, TokensIn, TokensOut, CacheWriteTokens, CacheWrite1hTokens, CacheReadTokens, Cost)
            VALUES
                (@SessionId, @UserId, @UsageDate, @Project, @Model, @TokensIn, @TokensOut, @CacheWriteTokens, @CacheWrite1hTokens, @CacheReadTokens, @Cost);
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync(); // disposing it uncommitted rolls it back
        var owner = await connection.QueryFirstOrDefaultAsync<string>(ownerSql, new { SessionId = sessionId }, transaction);
        if (owner is not null && !string.Equals(owner, userId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        await connection.ExecuteAsync(deleteSql, new { SessionId = sessionId }, transaction);
        await connection.ExecuteAsync(insertSql, rows, transaction); // once per row
        transaction.Commit();
        return true;
    }
}
