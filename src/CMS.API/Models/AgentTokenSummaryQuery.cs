namespace CMS.API.Models;

/// <summary>Request of POST /api/agent-token-daily/summary: an inclusive date range (both required, at most 366 days) and optional filters.</summary>
public class AgentTokenSummaryQuery
{
    public DateOnly? UsageDateFrom { get; set; }
    public DateOnly? UsageDateTo { get; set; }

    /// <summary>Exact UserId.</summary>
    public string? UserId { get; set; }

    /// <summary>Project contains this keyword.</summary>
    public string? Project { get; set; }

    /// <summary>Exact model id, e.g. claude-opus-5-5.</summary>
    public string? Model { get; set; }
}
