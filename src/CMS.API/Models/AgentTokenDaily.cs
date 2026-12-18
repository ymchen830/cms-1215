namespace CMS.API.Models;

/// <summary>
/// Row of dbo.vw_AgentTokenDaily: one user's tokens on one Taipei date, in one project, with one model, summed over sessions.
/// </summary>
public class AgentTokenDaily
{
    public string UserId { get; set; } = string.Empty;

    /// <summary>AppUser.UserName, for display.</summary>
    public string UserName { get; set; } = string.Empty;

    public DateOnly UsageDate { get; set; }
    public string Project { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;

    /// <summary>Every input token: plain input + cache write + cache read.</summary>
    public long TokensIn { get; set; }

    public long TokensOut { get; set; }
    public long CacheWriteTokens { get; set; }
    public long CacheReadTokens { get; set; }

    /// <summary>USD: the sum of the known costs; null only when every summed row is unpriced.</summary>
    public decimal? Cost { get; set; }

    /// <summary>True when some, but not all, of the summed rows are unpriced: Cost then covers only the priced ones.</summary>
    public bool CostPartlyUnknown { get; set; }
}
