namespace CMS.API.Models;

/// <summary>
/// Row of dbo.AgentTokenSession: the tokens one Claude Code session used on one Taipei date, in one project, with one model.
/// TokensIn is every input token (plain input + cache write + cache read); the cache tokens are also kept apart.
/// </summary>
public class AgentTokenSession
{
    public int Pkid { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public DateOnly UsageDate { get; set; }
    public string Project { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public long TokensIn { get; set; }
    public long TokensOut { get; set; }
    public long CacheWriteTokens { get; set; }

    /// <summary>The part of CacheWriteTokens written to the 1-hour cache (priced apart from the 5-minute one).</summary>
    public long CacheWrite1hTokens { get; set; }
    public long CacheReadTokens { get; set; }

    /// <summary>USD; null while the price of the model is unknown.</summary>
    public decimal? Cost { get; set; }

    public DateTime ReportedTime { get; set; }
}
