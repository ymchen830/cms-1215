namespace CMS.API.Models;

/// <summary>Search DTO for dbo.vw_AgentTokenDaily.</summary>
public class AgentTokenDailyQuery
{
    /// <summary>Exact UserId.</summary>
    public string? UserId { get; set; }

    /// <summary>Inclusive UsageDate range.</summary>
    public DateOnly? UsageDateFrom { get; set; }
    public DateOnly? UsageDateTo { get; set; }

    /// <summary>Project contains this keyword.</summary>
    public string? Project { get; set; }

    /// <summary>Exact model id, e.g. claude-opus-5-5.</summary>
    public string? Model { get; set; }
}
